using Application.Interfaces;
using Domain;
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

    // Déclaration d'une tâche par un enfant : tentative atomique, puis diagnostic en cas d'échec (page 6).
    public async Task<ResultatDeclaration> Declarer(string tacheId, string enfantId, string? cleIdempotence = null)
    {
        // 1. Tentative atomique
        var realisation = await _taches.TenterDeclarer(tacheId, enfantId, cleIdempotence);
        if (realisation is not null)
            return ResultatDeclaration.Reussite(realisation);

        // Déclaration renvoyée (même clé) : elle a déjà été prise en compte. On renvoie la réalisation
        // existante, sans rien recompter, même si la tâche a depuis atteint sa limite.
        if (cleIdempotence is not null)
        {
            var dejaEnregistree = await _taches.ObtenirRealisationParCle(tacheId, enfantId, cleIdempotence);
            if (dejaEnregistree is not null)
                return ResultatDeclaration.Reussite(dejaEnregistree);
        }

        // 2. Échec : lecture de diagnostic pour en trouver la cause.
        // L'ordre compte : une tâche invisible pour l'enfant est « introuvable » avant tout le reste.
        var tache = await _taches.ObtenirSansHistorique(tacheId);

        if (tache is null || (tache.TypeTache == TypeTache.Individuelle && tache.EnfantId != enfantId))
            return ResultatDeclaration.Echec(ErreurDeclaration.TacheIntrouvable);

        if (tache.Statut == StatutTache.Desactivee)
            return ResultatDeclaration.Echec(ErreurDeclaration.TacheIndisponible);

        return tache.TypeTache == TypeTache.Commune
            ? ResultatDeclaration.Echec(ErreurDeclaration.CommuneDejaDeclaree)
            : ResultatDeclaration.Echec(ErreurDeclaration.LimiteAtteinte);
    }
}
