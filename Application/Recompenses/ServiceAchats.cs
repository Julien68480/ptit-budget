using Application.Interfaces;

namespace Application.Recompenses;

/// <summary>
/// Cas d'usage de l'US2 côté parent (achats). Le pendant de AchatsController,
/// comme ServiceRealisations l'est pour RealisationsController.
/// </summary>
public class ServiceAchats
{
    private readonly IRecompenseRepository _recompenses;

    public ServiceAchats(IRecompenseRepository recompenses)
    {
        _recompenses = recompenses;
    }

    // Achats à délivrer par le parent, du plus ancien au plus récent.
    public Task<List<AchatEnAttente>> ListerEnAttente()
        => _recompenses.ListerAchatsEnAttente();
}
