namespace Application.Interfaces;

// Port de hachage des mots de passe : le cas d'usage « login » en dépend,
// l'implémentation (bibliothèque reconnue) vit dans Infrastructure.
public interface IHacheurMotDePasse
{
    // Renvoie une empreinte irréversible et salée (sel et réglages inclus dans la chaîne),
    // à stocker dans Utilisateur.Mdp. Deux appels avec le même mot de passe donnent deux résultats différents.
    string Hacher(string motDePasse);

    // Vrai si le mot de passe saisi correspond à l'empreinte enregistrée.
    // Ne lève pas d'exception pour un mauvais mot de passe : c'est un cas normal (→ 401 au login).
    bool Verifier(string hash, string motDePasse);
}
