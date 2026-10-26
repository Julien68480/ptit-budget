import { RealisationEnAttente } from '../domain/taches';
import { baseLocale } from './baseLocale';
import { CopieLocale } from './horsLigne';

// Copie locale des réalisations en attente vues par un parent (table « realisations_en_attente »).

type LigneRealisation = {
  id: string;
  titre: string;
  enfant_id: string;
  enfant_prenom: string;
  date_declaration: string;
  mis_a_jour_le: string;
};

// Remplace la copie de ce parent, en une transaction (même principe que enregistrerTaches).
export async function enregistrerRealisations(utilisateurId: string, realisations: RealisationEnAttente[]) {
  const base = await baseLocale();
  const maintenant = new Date().toISOString();

  await base.withExclusiveTransactionAsync(async (txn) => {
    await txn.runAsync('DELETE FROM realisations_en_attente WHERE utilisateur_id = ?', utilisateurId);
    for (const r of realisations) {
      await txn.runAsync(
        `INSERT INTO realisations_en_attente (utilisateur_id, id, titre, enfant_id, enfant_prenom,
                                              date_declaration, mis_a_jour_le)
         VALUES (?, ?, ?, ?, ?, ?, ?)`,
        utilisateurId, r.id, r.titre, r.enfant.id, r.enfant.prenom, r.dateDeclaration, maintenant,
      );
    }
  });
}

// Dernière copie de ce parent, plus anciennes déclarations en premier (même ordre que l'API).
export async function lireRealisations(utilisateurId: string): Promise<CopieLocale<RealisationEnAttente> | null> {
  const base = await baseLocale();
  const lignes = await base.getAllAsync<LigneRealisation>(
    'SELECT * FROM realisations_en_attente WHERE utilisateur_id = ? ORDER BY date_declaration',
    utilisateurId,
  );
  if (lignes.length === 0) return null;

  return {
    liste: lignes.map((l) => ({
      id: l.id,
      titre: l.titre,
      enfant: { id: l.enfant_id, prenom: l.enfant_prenom },
      dateDeclaration: l.date_declaration,
    })),
    misAJourLe: lignes[0].mis_a_jour_le,
  };
}
