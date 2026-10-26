import * as SQLite from 'expo-sqlite';

// Adapter de stockage local : SEUL endroit de l'app qui ouvre la base SQLite du téléphone.
// Décision du 26/10/2026 (CLAUDE.md, section 4) : SQLite garde une copie des données lues
// pour les afficher hors ligne. Jamais le token (il irait dans le stockage sécurisé).
//
// Le fichier ptit-budget.db vit dans le dossier privé de l'application : il survit à la
// fermeture de l'app, et disparaît si on la désinstalle.

// Évolutions du schéma, dans l'ordre. Chaque entrée fait passer la base de la version i à i + 1.
// On n'en modifie JAMAIS une déjà livrée : pour changer le schéma, on ajoute une entrée à la fin.
// SQLite retient la version atteinte dans PRAGMA user_version (un entier stocké dans le fichier).
const MIGRATIONS = [
  // Version 1 : copie des tâches de GET /tache, une ligne par tâche et par utilisateur.
  // La clé primaire (utilisateur_id, id) empêche les doublons, et sépare les copies de deux
  // enfants qui utiliseraient le même téléphone.
  `CREATE TABLE taches (
     utilisateur_id  TEXT    NOT NULL,
     id              TEXT    NOT NULL,
     titre           TEXT    NOT NULL,
     description     TEXT    NOT NULL,
     statut          TEXT    NOT NULL,
     type_tache      TEXT    NOT NULL,
     execution_max   INTEGER NOT NULL,
     execution_faite INTEGER NOT NULL,
     mis_a_jour_le   TEXT    NOT NULL,
     PRIMARY KEY (utilisateur_id, id)
   );`,

  // Version 2 : copie de GET /realisation/en-attente (côté parent). Ajoutée sans toucher à la
  // version 1 : sur un téléphone déjà en version 1, seule cette étape s'exécute et la copie
  // des tâches est conservée.
  `CREATE TABLE realisations_en_attente (
     utilisateur_id   TEXT NOT NULL,
     id               TEXT NOT NULL,
     titre            TEXT NOT NULL,
     enfant_id        TEXT NOT NULL,
     enfant_prenom    TEXT NOT NULL,
     date_declaration TEXT NOT NULL,
     mis_a_jour_le    TEXT NOT NULL,
     PRIMARY KEY (utilisateur_id, id)
   );`,

  // Version 3 : file des déclarations faites par l'enfant, envoyées dès que le serveur répond.
  // « numero » (AUTOINCREMENT) donne l'ordre d'envoi ; la clé d'idempotence, unique, est envoyée
  // à chaque essai dans l'en-tête Idempotency-Key : un renvoi ne compte jamais deux fois.
  `CREATE TABLE actions_en_attente (
     numero          INTEGER PRIMARY KEY AUTOINCREMENT,
     utilisateur_id  TEXT NOT NULL,
     type            TEXT NOT NULL,
     tache_id        TEXT NOT NULL,
     tache_titre     TEXT NOT NULL,
     cle_idempotence TEXT NOT NULL UNIQUE,
     cree_le         TEXT NOT NULL
   );`,
];

// Une seule ouverture pour toute l'app : la promesse est gardée, et tous les appels l'attendent.
let ouverture: Promise<SQLite.SQLiteDatabase> | null = null;

export function baseLocale(): Promise<SQLite.SQLiteDatabase> {
  ouverture ??= ouvrir();
  return ouverture;
}

async function ouvrir() {
  const base = await SQLite.openDatabaseAsync('ptit-budget.db');
  await migrer(base);
  return base;
}

// Applique les migrations manquantes, chacune dans sa transaction : si l'une échoue,
// la base reste à la version précédente, jamais à moitié migrée.
async function migrer(base: SQLite.SQLiteDatabase) {
  const ligne = await base.getFirstAsync<{ user_version: number }>('PRAGMA user_version');
  const versionActuelle = ligne?.user_version ?? 0;

  for (let version = versionActuelle; version < MIGRATIONS.length; version++) {
    await base.withExclusiveTransactionAsync(async (txn) => {
      await txn.execAsync(MIGRATIONS[version]);
      await txn.execAsync(`PRAGMA user_version = ${version + 1}`);
    });
  }
}
