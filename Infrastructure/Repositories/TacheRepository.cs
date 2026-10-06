using Application.Interfaces;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Infrastructure.Repositories;

public class TacheRepository : ITacheRepository
{
    private readonly MongoDbContext _context;

    public TacheRepository(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<List<Tache>> ListerVisiblesSansHistorique(string enfantId)
    {
        // Visibles = Communes OU Individuelles assignées à cet enfant.
        var filtre = Builders<Tache>.Filter.Or(
            Builders<Tache>.Filter.Eq(t => t.TypeTache, TypeTache.Commune),
            Builders<Tache>.Filter.Eq(t => t.EnfantId, enfantId));

        // Projection côté Mongo : l'historique (seul champ volumineux) n'est jamais transféré.
        return await _context.Taches
            .Find(filtre)
            .Project<Tache>(Builders<Tache>.Projection.Exclude(t => t.Realisations))
            .ToListAsync();
    }
}
