import { RealisationEnAttente, Tache } from '../domain/taches';
import { ActionEnAttente, listerActions, retirerAction } from './actionsLocales';
import { appelerApi, ErreurApi } from './api';
import { avecRepliHorsLigne, ListeAvecRepli } from './horsLigne';
import { enregistrerRealisations, lireRealisations } from './realisationsLocales';
import { enregistrerTaches, lireTaches } from './tachesLocales';

// Côté enfant : ses tâches (l'API sait qui il est grâce au token).
export function listerMesTaches() {
  return appelerApi<Tache[]>('/tache');
}

// Côté enfant : déclarer qu'une tâche est faite (US1). Réponse 200 { id, statut } ;
// les refus (404, 409, 422) arrivent en ErreurApi avec le message de l'API.
// La clé d'idempotence permet de renvoyer la même déclaration sans qu'elle compte deux fois.
export function declarerTache(tacheId: string, cleIdempotence: string) {
  return appelerApi<{ id: string; statut: string }>(`/tache/${tacheId}/declarer`, {
    methode: 'POST',
    entetes: { 'Idempotency-Key': cleIdempotence },
  });
}

// Côté parent : les réalisations déclarées, plus anciennes en premier.
export function listerRealisationsEnAttente() {
  return appelerApi<RealisationEnAttente[]>('/realisation/en-attente');
}

// Envoie les déclarations en file, dans l'ordre. Renvoie les messages des déclarations que
// le serveur a refusées (à montrer à l'enfant). S'arrête au premier envoi qui n'aboutit pas :
// les suivantes attendent avec lui le prochain essai.
export async function envoyerDeclarationsEnFile(utilisateurId: string): Promise<string[]> {
  const refus: string[] = [];
  const actions = await listerActions(utilisateurId);
  if (__DEV__ && actions.length > 0) console.log(`[file] ${actions.length} déclaration(s) à envoyer`);
  for (const action of actions) {
    try {
      await declarerTache(action.tacheId, action.cleIdempotence);
      await retirerAction(action.numero);               // acceptée (ou déjà reçue) : fini
    } catch (e) {
      // Pas de réponse (0), session expirée (401), erreur du serveur (5xx) : on réessaiera plus tard.
      if (!(e instanceof ErreurApi) || e.statut === 0 || e.statut === 401 || e.statut >= 500) {
        if (__DEV__) console.log(`[file] envoi interrompu (${e instanceof ErreurApi ? e.statut : e}), la file attend`);
        break;
      }
      // Refus métier (404, 409, 422…) : la renvoyer ne changerait rien. On la retire et on prévient.
      await retirerAction(action.numero);
      refus.push(`« ${action.tacheTitre} » n'a pas pu être envoyée : ${e.message}`);
    }
  }
  return refus;
}

// Ce que l'écran de l'enfant reçoit : ses tâches (fraîches ou copie), les déclarations encore
// en file, et les refus de l'envoi qui vient d'avoir lieu.
export type MesTaches = ListeAvecRepli<Tache> & { enAttente: ActionEnAttente[]; refus: string[] };

// Versions utilisées par les écrans : avec repli sur la copie SQLite quand le serveur est injoignable.
// utilisateurId sert seulement à ranger / retrouver SA copie sur le téléphone ;
// côté API, l'identité vient toujours du token.
export async function chargerMesTaches(utilisateurId: string): Promise<MesTaches> {
  // D'abord la file, puis la liste : la liste relue tient compte des déclarations envoyées.
  const refus = await envoyerDeclarationsEnFile(utilisateurId);
  const taches = await avecRepliHorsLigne(
    listerMesTaches,
    (liste) => enregistrerTaches(utilisateurId, liste),
    () => lireTaches(utilisateurId),
  );
  return { ...taches, enAttente: await listerActions(utilisateurId), refus };
}

export function chargerRealisationsEnAttente(utilisateurId: string) {
  return avecRepliHorsLigne(
    listerRealisationsEnAttente,
    (realisations) => enregistrerRealisations(utilisateurId, realisations),
    () => lireRealisations(utilisateurId),
  );
}
