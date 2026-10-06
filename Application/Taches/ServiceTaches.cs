using Application.Interfaces;
using Domain.Entites;

namespace Application.Taches;

/// <summary>
/// Cas d'usage de l'US1 côté tâches. Le controller n'appelle que ce service,
/// jamais directement un repository.
/// </summary>
public class ServiceTaches
{
    private readonly ITacheRepository _taches;

    public ServiceTaches(ITacheRepository taches)
    {
        _taches = taches;
    }

    // Tâches visibles par l'enfant (les siennes + les Communes), sans historique.
    public Task<List<Tache>> ListerPourEnfant(string enfantId)
        => _taches.ListerVisiblesSansHistorique(enfantId);
}
