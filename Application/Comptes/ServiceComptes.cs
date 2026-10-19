using Application.Interfaces;
using Domain.Entites;

namespace Application.Comptes;

/// <summary>
/// Cas d'usage « le parent crée le compte d'un enfant » (POST /enfant, étape 9).
/// Une seule famille dans le MVP : le parent, présent via le jeu de données, crée les comptes de ses enfants.
/// </summary>
public class ServiceComptes
{
    private readonly IEnfantRepository _enfants;
    private readonly IHacheurMotDePasse _hacheur;

    public ServiceComptes(IEnfantRepository enfants, IHacheurMotDePasse hacheur)
    {
        _enfants = enfants;
        _hacheur = hacheur;
    }

    public async Task<ResultatCreationEnfant> CreerEnfant(string pseudo, string motDePasse, string nom, string prenom)
    {
        // 1. Même normalisation qu'au login, sinon le compte créé ne pourrait pas se connecter
        var pseudoNormalise = Utilisateur.NormaliserPseudo(pseudo);

        // 2. Les règles d'abord : un refus ne coûte rien (le hachage, lui, est volontairement lent)
        if (!Utilisateur.PseudoEstValide(pseudoNormalise))
            return ResultatCreationEnfant.Echec(ErreurCreationEnfant.PseudoInvalide);
        if (!Utilisateur.MotDePasseEstValide(motDePasse))
            return ResultatCreationEnfant.Echec(ErreurCreationEnfant.MotDePasseInvalide);

        // 3. Un Enfant : le rôle découle du type, le client ne peut pas le choisir ; solde de départ 0
        var enfant = new Enfant
        {
            Pseudo = pseudoNormalise,
            Mdp = _hacheur.Hacher(motDePasse),   // jamais le mot de passe en clair
            Nom = nom.Trim(),
            Prenom = prenom.Trim(),
            Solde = 0,
        };

        // 4. Insertion directe : l'index unique tranche, même pour deux créations simultanées
        if (!await _enfants.TenterCreer(enfant))
            return ResultatCreationEnfant.Echec(ErreurCreationEnfant.PseudoDejaPris);

        return ResultatCreationEnfant.Reussite(enfant);
    }
}
