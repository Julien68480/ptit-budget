namespace Domain.Entites;

/// <summary>
/// Classe de base des documents de la collection "utilisateurs".
/// Abstraite : un utilisateur est toujours soit un Enfant, soit un Parent.
/// Le champ "role" en base sert de discriminant (configuré côté Infrastructure).
/// </summary>
public abstract class Utilisateur
{
    public string Id { get; set; } = string.Empty;
    public string Pseudo { get; set; } = string.Empty;
    public string Mdp { get; set; } = string.Empty; // toujours haché, jamais en clair
    public string Nom { get; set; } = string.Empty;
    public string Prenom { get; set; } = string.Empty;

    // Pseudo stocké et comparé sans espaces autour et en minuscules : « Arya » et « arya » sont le même compte.
    // Même règle à la création du compte (POST /enfant) et au login, sinon un compte créé ne pourrait plus se connecter.
    public static string NormaliserPseudo(string pseudo) => pseudo.Trim().ToLowerInvariant();

    // Dérivé du type réel de l'objet : impossible d'avoir un Enfant avec Role = Parent.
    public abstract Role Role { get; }
}