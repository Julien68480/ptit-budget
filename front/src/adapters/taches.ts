import { RealisationEnAttente, Tache } from '../domain/taches';
import { appelerApi } from './api';
import { avecRepliHorsLigne } from './horsLigne';
import { enregistrerRealisations, lireRealisations } from './realisationsLocales';
import { enregistrerTaches, lireTaches } from './tachesLocales';

// Côté enfant : ses tâches (l'API sait qui il est grâce au token).
export function listerMesTaches() {
  return appelerApi<Tache[]>('/tache');
}

// Côté enfant : déclarer qu'une tâche est faite (US1). Réponse 200 { id, statut } ;
// les refus (404, 409, 422) arrivent en ErreurApi avec le message de l'API.
export function declarerTache(tacheId: string) {
  return appelerApi<{ id: string; statut: string }>(`/tache/${tacheId}/declarer`, { methode: 'POST' });
}

// Côté parent : les réalisations déclarées, plus anciennes en premier.
export function listerRealisationsEnAttente() {
  return appelerApi<RealisationEnAttente[]>('/realisation/en-attente');
}

// Versions utilisées par les écrans : avec repli sur la copie SQLite quand le serveur est injoignable.
// utilisateurId sert seulement à ranger / retrouver SA copie sur le téléphone ;
// côté API, l'identité vient toujours du token.
export function chargerMesTaches(utilisateurId: string) {
  return avecRepliHorsLigne(
    listerMesTaches,
    (taches) => enregistrerTaches(utilisateurId, taches),
    () => lireTaches(utilisateurId),
  );
}

export function chargerRealisationsEnAttente(utilisateurId: string) {
  return avecRepliHorsLigne(
    listerRealisationsEnAttente,
    (realisations) => enregistrerRealisations(utilisateurId, realisations),
    () => lireRealisations(utilisateurId),
  );
}
