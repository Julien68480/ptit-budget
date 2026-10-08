namespace Application.Recompenses;

// Une baisse de prix appliquée par la routine d'inactivité.
// EnfantId : null pour une Commune (prix à la racine), l'enfant concerné pour une Individuelle.
public record BaisseAppliquee(string RecompenseId, string Titre, string? EnfantId, int AncienPrix, int NouveauPrix);
