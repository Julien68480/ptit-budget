using Application.Interfaces;

namespace Application.Taches;

/// <summary>
/// Cas d'usage de l'US1 côté parent (réalisations). Le pendant de RealisationsController,
/// comme ServiceTaches l'est pour TachesController.
/// </summary>
public class ServiceRealisations
{
    private readonly ITacheRepository _taches;

    public ServiceRealisations(ITacheRepository taches)
    {
        _taches = taches;
    }

    // Réalisations à valider par le parent, de la plus ancienne à la plus récente.
    public Task<List<RealisationEnAttente>> ListerEnAttente()
        => _taches.ListerRealisationsEnAttente();
}
