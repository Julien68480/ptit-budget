import { RealisationEnAttente, Tache } from '../domain/taches';
import { appelerApi, ErreurApi } from './api';
import { enregistrerTaches, lireTaches } from './tachesLocales';

// Côté enfant : ses tâches (l'API sait qui il est grâce au token).
export function listerMesTaches() {
  return appelerApi<Tache[]>('/tache');
}

// Ce que l'écran affiche : la liste fraîche de l'API, ou la dernière copie locale (hors ligne).
export type MesTaches =
  | { taches: Tache[]; horsLigne: false }
  | { taches: Tache[]; horsLigne: true; misAJourLe: string };

// Tâches de l'enfant, avec repli sur la copie SQLite quand le serveur est injoignable.
// utilisateurId sert seulement à ranger / retrouver SA copie sur le téléphone ;
// côté API, l'identité vient toujours du token.
export async function chargerMesTaches(utilisateurId: string): Promise<MesTaches> {
  try {
    const taches = await listerMesTaches();
    try {
      await enregistrerTaches(utilisateurId, taches);
    } catch (e) {
      // Copie impossible (stockage plein…) : on affiche quand même la liste reçue.
      if (__DEV__) console.warn('Copie locale des tâches impossible', e);
    }
    return { taches, horsLigne: false };
  } catch (e) {
    // Seul le cas « serveur injoignable » (statut 0) bascule sur la copie. Une 401, une 500…
    // ne sont pas des problèmes de réseau : on laisse l'erreur remonter jusqu'à l'écran.
    if (!(e instanceof ErreurApi) || e.statut !== 0) throw e;

    const copie = await lireTaches(utilisateurId);
    if (copie === null) throw e;   // jamais rien chargé sur ce téléphone : rien à montrer
    return { taches: copie.taches, horsLigne: true, misAJourLe: copie.misAJourLe };
  }
}

// Côté parent : les réalisations déclarées, plus anciennes en premier.
export function listerRealisationsEnAttente() {
  return appelerApi<RealisationEnAttente[]>('/realisation/en-attente');
}
