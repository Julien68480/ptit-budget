import { ErreurApi } from './api';

// Repli hors ligne commun à tous les écrans de consultation (décision du 26/10/2026) :
// on lit l'API ; si ça marche, on garde une copie sur le téléphone ; si le serveur est
// injoignable, on affiche la dernière copie, avec sa date.

export type CopieLocale<T> = { liste: T[]; misAJourLe: string };

// Ce que l'écran reçoit : la liste fraîche de l'API, ou la dernière copie (hors ligne).
export type ListeAvecRepli<T> =
  | { liste: T[]; horsLigne: false }
  | { liste: T[]; horsLigne: true; misAJourLe: string };

export async function avecRepliHorsLigne<T>(
  depuisApi: () => Promise<T[]>,
  enregistrer: (liste: T[]) => Promise<void>,
  lireCopie: () => Promise<CopieLocale<T> | null>,
): Promise<ListeAvecRepli<T>> {
  try {
    const liste = await depuisApi();
    try {
      await enregistrer(liste);
    } catch (e) {
      // Copie impossible (stockage plein…) : on affiche quand même la liste reçue.
      if (__DEV__) console.warn('Copie locale impossible', e);
    }
    return { liste, horsLigne: false };
  } catch (e) {
    // Seul le cas « serveur injoignable » (statut 0) bascule sur la copie. Une 401, une 500…
    // ne sont pas des problèmes de réseau : on laisse l'erreur remonter jusqu'à l'écran.
    if (!(e instanceof ErreurApi) || e.statut !== 0) throw e;

    const copie = await lireCopie();
    if (__DEV__) console.log(`[hors ligne] serveur injoignable, copie locale ${copie ? 'trouvée' : 'ABSENTE'}`);
    if (copie === null) throw e;   // jamais rien chargé sur ce téléphone : rien à montrer
    return { liste: copie.liste, horsLigne: true, misAJourLe: copie.misAJourLe };
  }
}
