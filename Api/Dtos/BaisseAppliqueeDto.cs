using Application.Recompenses;

namespace Api.Dtos;

// Réponse de POST /recompense/baisse-inactivite : une ligne par baisse appliquée.
// enfantId vaut null pour une Commune.
public record BaisseAppliqueeDto(string RecompenseId, string Titre, string? EnfantId, int AncienPrix, int NouveauPrix)
{
    public static BaisseAppliqueeDto Depuis(BaisseAppliquee b) =>
        new(b.RecompenseId, b.Titre, b.EnfantId, b.AncienPrix, b.NouveauPrix);
}
