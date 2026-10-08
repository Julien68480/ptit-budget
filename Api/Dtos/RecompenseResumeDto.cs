using Application.Recompenses;
using Domain;

namespace Api.Dtos;

// Réponse de GET /recompense : exactement les champs du contrat (page 5), rien de plus.
// Statut ajouté le 08/10/2026 : l'appli grise une récompense Verrouillee ou Desactivee, comme pour les tâches.
public record RecompenseResumeDto(
    string Id,
    string Titre,
    int PrixActuel,
    int Stock,
    TypeRecompense TypeRecompense,
    StatutRecompense Statut)
{
    public static RecompenseResumeDto Depuis(RecompenseVisible recompense) => new(
        recompense.Id, recompense.Titre, recompense.PrixActuel,
        recompense.Stock, recompense.TypeRecompense, recompense.Statut);
}
