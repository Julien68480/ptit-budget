import { Session } from '../domain/session';
import { appelerApi, definirToken } from './api';

// Réponse de POST /auth/login (page 5) : expiresIn (en secondes) n'est pas utilisé pour l'instant,
// une 401 suffit à détecter un token expiré.
type ReponseConnexion = Session & { expiresIn: number };

export async function seConnecter(pseudo: string, mdp: string): Promise<Session> {
  const reponse = await appelerApi<ReponseConnexion>('/auth/login', {
    methode: 'POST',
    corps: { pseudo, mdp },
  });
  definirToken(reponse.token);   // tous les appels suivants partiront avec ce token
  return { token: reponse.token, role: reponse.role, id: reponse.id };
}

export function seDeconnecter() {
  definirToken(null);
}
