using Domain;
using Domain.Entites;

namespace Api.Dtos;

// Réponse de GET /tache : exactement les champs du contrat (page 5), rien de plus.
public record TacheResumeDto(
    string Id,
    string Titre,
    string Description,
    StatutTache Statut,
    TypeTache TypeTache,
    int ExecutionMax,
    int ExecutionFaite)
{
    public static TacheResumeDto Depuis(Tache tache) => new(
        tache.Id, tache.Titre, tache.Description, tache.Statut,
        tache.TypeTache, tache.ExecutionMax, tache.ExecutionFaite);
}
