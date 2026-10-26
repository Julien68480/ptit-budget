import { useCallback, useEffect, useState } from 'react';
import { ErreurApi } from '../adapters/api';

// Charge une donnée de l'API à l'ouverture de l'écran, et permet de la recharger
// (geste « tirer vers le bas »). Évite de réécrire chargement/erreur dans chaque écran.
export function useChargement<T>(charger: () => Promise<T>) {
  const [donnees, setDonnees] = useState<T | null>(null);
  const [erreur, setErreur] = useState<string | null>(null);
  const [chargement, setChargement] = useState(true);

  const actualiser = useCallback(async () => {
    setChargement(true);
    setErreur(null);
    try {
      setDonnees(await charger());
    } catch (e) {
      setErreur(e instanceof ErreurApi ? e.message : 'Erreur inattendue.');
    } finally {
      setChargement(false);
    }
  }, [charger]);

  useEffect(() => {
    actualiser();
  }, [actualiser]);

  return { donnees, erreur, chargement, actualiser };
}
