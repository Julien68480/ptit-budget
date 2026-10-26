// Adapter HTTP : SEUL endroit de l'app qui parle à l'API.
// Les écrans n'appellent jamais fetch eux-mêmes : ils passent par appelerApi, qui
//   - préfixe l'adresse de l'API (lue dans front/.env, EXPO_PUBLIC_API_URL),
//   - ajoute le token « Authorization: Bearer » une fois connecté,
//   - traduit les erreurs (décision du 19/10/2026) :
//       401 → token absent/expiré : on oublie la session, retour à l'écran de connexion ;
//       403 → mauvais rôle : message neutre « Action non autorisée » (ne devrait jamais arriver) ;
//       autres (404, 409, 422…) → le message de l'API (champ title du ProblemDetails) pour l'écran.

const ADRESSE_API = process.env.EXPO_PUBLIC_API_URL;

export class ErreurApi extends Error {
  constructor(public statut: number, message: string) {
    super(message);
  }
}

// Token courant, gardé en mémoire seulement (perdu à la fermeture de l'app, voulu pour l'instant).
let token: string | null = null;
// Fonction fournie par App.tsx, appelée sur une 401 pour revenir à l'écran de connexion.
let surSessionExpiree: () => void = () => {};

export function definirToken(nouveauToken: string | null) {
  token = nouveauToken;
}

export function quandSessionExpiree(action: () => void) {
  surSessionExpiree = action;
}

type Options = { methode?: 'GET' | 'POST'; corps?: unknown; entetes?: Record<string, string> };

export async function appelerApi<T>(chemin: string, options: Options = {}): Promise<T> {
  if (!ADRESSE_API) {
    throw new ErreurApi(0, 'Adresse de l\'API absente : créer front/.env à partir de .env.example.');
  }

  const entetes: Record<string, string> = { 'Content-Type': 'application/json', ...options.entetes };
  if (token) {
    entetes.Authorization = `Bearer ${token}`;
  }

  let reponse: Response;
  try {
    reponse = await fetch(`${ADRESSE_API}${chemin}`, {
      method: options.methode ?? 'GET',
      headers: entetes,
      body: options.corps === undefined ? undefined : JSON.stringify(options.corps),
    });
  } catch {
    // fetch ne lève une exception que si la requête n'a pas pu partir ou n'a pas eu de réponse
    // (mauvaise adresse, téléphone sur un autre réseau, serveur arrêté).
    throw new ErreurApi(0, 'Serveur injoignable. Vérifiez la connexion du téléphone.');
  }

  if (reponse.ok) {
    const texte = await reponse.text();          // certaines routes répondent 200 sans corps
    return (texte ? JSON.parse(texte) : undefined) as T;
  }

  // Une 401 alors qu'on avait un token = session expirée. Sans token (login raté), on laisse
  // simplement le message « Pseudo ou mot de passe incorrect » à l'écran de connexion.
  if (reponse.status === 401 && token) {
    definirToken(null);
    surSessionExpiree();
    throw new ErreurApi(401, 'Session expirée, reconnectez-vous.');
  }
  if (reponse.status === 403) {
    if (__DEV__) console.warn(`403 inattendue sur ${chemin}`);   // bug du front si ça arrive
    throw new ErreurApi(403, 'Action non autorisée.');
  }

  // Les erreurs de l'API sont des ProblemDetails : le message lisible est dans « title ».
  let message = `Erreur ${reponse.status}`;
  try {
    const probleme = await reponse.json();
    if (probleme?.title) message = probleme.title;
  } catch {
    // corps absent ou pas en JSON : on garde « Erreur <code> »
  }
  throw new ErreurApi(reponse.status, message);
}
