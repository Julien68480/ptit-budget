import * as Crypto from 'expo-crypto';
import { Tache } from '../domain/taches';
import { baseLocale } from './baseLocale';

// File des actions de l'utilisateur pas encore acceptées par le serveur (table « actions_en_attente »).
// Seule action mise en file pour l'instant : déclarer une tâche (décision du 26/10/2026 :
// l'achat et la validation par le parent exigent le réseau).

export type ActionEnAttente = {
  numero: number;
  tacheId: string;
  tacheTitre: string;
  cleIdempotence: string;
  creeLe: string;
};

type LigneAction = {
  numero: number;
  tache_id: string;
  tache_titre: string;
  cle_idempotence: string;
  cree_le: string;
};

// Met une déclaration en file. La clé est créée ICI, une seule fois : tous les essais d'envoi
// de cette déclaration réutiliseront la même, c'est ce qui permet au serveur de reconnaître un renvoi.
export async function mettreEnFileDeclaration(utilisateurId: string, tache: Tache) {
  const base = await baseLocale();
  await base.runAsync(
    `INSERT INTO actions_en_attente (utilisateur_id, type, tache_id, tache_titre, cle_idempotence, cree_le)
     VALUES (?, 'declarer', ?, ?, ?, ?)`,
    utilisateurId, tache.id, tache.titre, Crypto.randomUUID(), new Date().toISOString(),
  );
}

// Actions de cet utilisateur, dans l'ordre où elles ont été faites.
export async function listerActions(utilisateurId: string): Promise<ActionEnAttente[]> {
  const base = await baseLocale();
  const lignes = await base.getAllAsync<LigneAction>(
    'SELECT * FROM actions_en_attente WHERE utilisateur_id = ? ORDER BY numero',
    utilisateurId,
  );
  return lignes.map((l) => ({
    numero: l.numero,
    tacheId: l.tache_id,
    tacheTitre: l.tache_titre,
    cleIdempotence: l.cle_idempotence,
    creeLe: l.cree_le,
  }));
}

export async function retirerAction(numero: number) {
  const base = await baseLocale();
  await base.runAsync('DELETE FROM actions_en_attente WHERE numero = ?', numero);
}
