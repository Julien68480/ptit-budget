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

    // Format d'un pseudo (décision du 14/10/2026), vérifié APRÈS normalisation : 3 à 20 caractères,
    // lettres minuscules sans accent, chiffres, « _ » et « - ». Pas d'espace, pas d'accent : facile à taper sur mobile.
    public static bool PseudoEstValide(string pseudoNormalise)
        => System.Text.RegularExpressions.Regex.IsMatch(pseudoNormalise, "^[a-z0-9_-]{3,20}$");

    // Mot de passe : 8 caractères minimum, et 72 OCTETS maximum (et non 72 caractères) :
    // bcrypt ignore tout ce qui dépasse 72 octets, et un émoji en prend 4 en UTF-8.
    public static bool MotDePasseEstValide(string motDePasse)
        => motDePasse.Length >= 8 && System.Text.Encoding.UTF8.GetByteCount(motDePasse) <= 72;

    // Dérivé du type réel de l'objet : impossible d'avoir un Enfant avec Role = Parent.
    public abstract Role Role { get; }
}