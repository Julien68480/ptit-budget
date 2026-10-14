using Application.Interfaces;
using Domain.Entites;

namespace Application.Connexion;

/// <summary>
/// Cas d'usage « se connecter » (POST /auth/login) : vérifie pseudo + mot de passe et fabrique le token.
/// Ne dit jamais POURQUOI une connexion est refusée (pseudo inconnu ou mot de passe faux) :
/// le controller ne peut donc pas laisser fuiter quels pseudos existent.
/// </summary>
public class ServiceConnexion
{
    // Empreinte d'un mot de passe aléatoire, jamais attribué : vérifiée quand le pseudo est inconnu,
    // pour que la réponse prenne le même temps qu'un mauvais mot de passe (bcrypt ≈ 0,25 s).
    // Calculée une seule fois, au premier login inconnu, puis gardée en mémoire.
    private static string? _empreinteFactice;

    private readonly IUtilisateurRepository _utilisateurs;
    private readonly IHacheurMotDePasse _hacheur;
    private readonly IGenerateurToken _generateurToken;

    public ServiceConnexion(IUtilisateurRepository utilisateurs, IHacheurMotDePasse hacheur, IGenerateurToken generateurToken)
    {
        _utilisateurs = utilisateurs;
        _hacheur = hacheur;
        _generateurToken = generateurToken;
    }

    // Renvoie null si la connexion est refusée, quelle qu'en soit la raison.
    public async Task<ResultatConnexion?> SeConnecter(string pseudo, string motDePasse)
    {
        // 1. Même règle qu'à la création du compte
        var utilisateur = await _utilisateurs.TrouverParPseudo(Utilisateur.NormaliserPseudo(pseudo));

        // 2. Pseudo inconnu : on vérifie quand même (contre l'empreinte factice) pour ne pas répondre plus vite
        if (utilisateur is null)
        {
            _empreinteFactice ??= _hacheur.Hacher(Guid.NewGuid().ToString());
            _hacheur.Verifier(_empreinteFactice, motDePasse);
            return null;
        }

        // 3. Mot de passe faux (ou empreinte invalide en base) : même refus
        if (!_hacheur.Verifier(utilisateur.Mdp, motDePasse))
            return null;

        // 4. Connexion acceptée : token signé portant l'id et le rôle
        var (token, expiresIn) = _generateurToken.Generer(utilisateur);
        return new ResultatConnexion(token, expiresIn, utilisateur.Role, utilisateur.Id);
    }
}
