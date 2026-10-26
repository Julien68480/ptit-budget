import { Tache } from '../domain/taches';
import { baseLocale } from './baseLocale';

// Copie locale des tâches d'un utilisateur (table « taches » de baseLocale.ts).

// Une ligne de la table, telle que SQLite la renvoie (noms des colonnes en snake_case).
type LigneTache = {
  id: string;
  titre: string;
  description: string;
  statut: Tache['statut'];
  type_tache: Tache['typeTache'];
  execution_max: number;
  execution_faite: number;
  mis_a_jour_le: string;
};

export type TachesLocales = { taches: Tache[]; misAJourLe: string };

// Remplace la copie de cet utilisateur par la liste reçue de l'API.
// Tout dans UNE transaction exclusive : si l'app s'arrête au milieu, SQLite annule tout et
// l'ancienne copie reste entière (jamais une liste à moitié effacée).
export async function enregistrerTaches(utilisateurId: string, taches: Tache[]) {
  const base = await baseLocale();
  const maintenant = new Date().toISOString();

  await base.withExclusiveTransactionAsync(async (txn) => {
    await txn.runAsync('DELETE FROM taches WHERE utilisateur_id = ?', utilisateurId);
    for (const t of taches) {
      // Requête paramétrée (?) : les valeurs ne sont jamais collées dans le texte SQL.
      await txn.runAsync(
        `INSERT INTO taches (utilisateur_id, id, titre, description, statut, type_tache,
                             execution_max, execution_faite, mis_a_jour_le)
         VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)`,
        utilisateurId, t.id, t.titre, t.description, t.statut, t.typeTache,
        t.executionMax, t.executionFaite, maintenant,
      );
    }
  });
}

// Dernière copie de cet utilisateur, ou null s'il n'y en a jamais eu
// (aucun chargement réussi sur ce téléphone).
export async function lireTaches(utilisateurId: string): Promise<TachesLocales | null> {
  const base = await baseLocale();
  const lignes = await base.getAllAsync<LigneTache>(
    'SELECT * FROM taches WHERE utilisateur_id = ? ORDER BY rowid',
    utilisateurId,
  );
  if (lignes.length === 0) return null;

  return {
    taches: lignes.map((l) => ({
      id: l.id,
      titre: l.titre,
      description: l.description,
      statut: l.statut,
      typeTache: l.type_tache,
      executionMax: l.execution_max,
      executionFaite: l.execution_faite,
    })),
    misAJourLe: lignes[0].mis_a_jour_le,
  };
}
