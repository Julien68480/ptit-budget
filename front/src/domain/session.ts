// Ce que l'application garde après un login réussi (réponse de POST /auth/login, page 5 - API).
// Le rôle et l'id viennent du serveur : l'app s'en sert seulement pour choisir les écrans,
// la vraie vérification des droits reste faite par l'API à chaque appel (token).

export type Role = 'Enfant' | 'Parent';

export type Session = {
  token: string;
  role: Role;
  id: string;
};
