using Application.Interfaces;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Infrastructure.Repositories;

public class RecompenseRepository : IRecompenseRepository
{
    private readonly MongoDbContext _context;

    public RecompenseRepository(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<List<Recompense>> ListerVisiblesSansHistorique(string enfantId)
    {
        // Visibles = Communes OU Individuelles dont un élément de parEnfant concerne cet enfant ($elemMatch).
        var filtre = Builders<Recompense>.Filter.Or(
            Builders<Recompense>.Filter.Eq(r => r.TypeRecompense, TypeRecompense.Commune),
            Builders<Recompense>.Filter.ElemMatch(r => r.ParEnfant, e => e.EnfantId == enfantId));

        // Projection côté Mongo : l'historique des achats (seul champ qui grossit) n'est jamais transféré.
        // parEnfant reste complet (un élément par enfant, volume borné) : le service y choisit l'état de l'enfant.
        return await _context.Recompenses
            .Find(filtre)
            .Project<Recompense>(Builders<Recompense>.Projection.Exclude(r => r.Achats))
            .ToListAsync();
    }
}
