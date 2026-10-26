import { RealisationEnAttente, Tache } from '../domain/taches';
import { appelerApi } from './api';

// Côté enfant : ses tâches (l'API sait qui il est grâce au token).
export function listerMesTaches() {
  return appelerApi<Tache[]>('/tache');
}

// Côté parent : les réalisations déclarées, plus anciennes en premier.
export function listerRealisationsEnAttente() {
  return appelerApi<RealisationEnAttente[]>('/realisation/en-attente');
}
