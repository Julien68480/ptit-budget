// Formes des réponses de l'API (page 5), telles que l'app les reçoit.

export type StatutTache = 'Disponible' | 'Verrouillee' | 'Desactivee';

// GET /tache : tâches visibles par l'enfant connecté (ses Individuelles + les Communes).
export type Tache = {
  id: string;
  titre: string;
  description: string;
  statut: StatutTache;
  typeTache: 'Individuelle' | 'Commune';
  executionMax: number;
  executionFaite: number;
};

// GET /realisation/en-attente : déclarations des enfants que le parent doit traiter.
export type RealisationEnAttente = {
  id: string;
  titre: string;
  enfant: { id: string; prenom: string };
  dateDeclaration: string;   // date ISO envoyée par l'API
};
