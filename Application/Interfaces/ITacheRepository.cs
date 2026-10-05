using Domain.Entites;

namespace Application.Interfaces;

public interface ITacheRepository
{
    // Tâches visibles par cet enfant (ses tâches Individuelles + toutes les Communes),
    // SANS leur historique de réalisations : projection faite côté MongoDB.
    Task<List<Tache>> ListerVisiblesSansHistorique(string enfantId);
}
