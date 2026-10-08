namespace Application.Recompenses;

// Causes métier d'échec d'une action du parent sur un achat (valider, et bientôt refuser).
public enum ErreurAchatParent
{
    AchatIntrouvable,   // 404
    DejaTraite,         // 409 : achat déjà validé ou refusé
}

// Soit une validation réussie (id de l'achat + nouveau prix), soit une erreur, jamais les deux.
public record ResultatValidationAchat(string? AchatId, int? NouveauPrix, ErreurAchatParent? Erreur)
{
    public static ResultatValidationAchat Reussite(string achatId, int nouveauPrix) => new(achatId, nouveauPrix, null);

    public static ResultatValidationAchat Echec(ErreurAchatParent erreur) => new(null, null, erreur);
}
