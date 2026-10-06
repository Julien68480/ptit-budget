using Application.Interfaces;
using Domain;
using Domain.Entites;
using MongoDB.Bson;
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

    public async Task<Realisation?> TenterDeclarer(string tacheId, string enfantId)
    {
        // Sous-document : son Id n'est pas généré par le driver, on le crée ici.
        var realisation = new Realisation
        {
            Id = ObjectId.GenerateNewId().ToString(),
            EnfantId = enfantId,
            DateDeclaration = DateTime.UtcNow,
            Statut = StatutRealisation.DeclareeFaite,
        };

        // Étape 1, atomique : toutes les conditions sont testées et toutes les écritures
        // faites en une seule opération. La condition sur le compteur ($expr) garantit
        // qu'il ne dépasse jamais la limite, même avec deux déclarations simultanées.
        var filtre = Builders<Tache>.Filter.And(
            Builders<Tache>.Filter.Eq(t => t.Id, tacheId),
            Builders<Tache>.Filter.Eq(t => t.Statut, StatutTache.Disponible),
            Builders<Tache>.Filter.Or(
                Builders<Tache>.Filter.Eq(t => t.TypeTache, TypeTache.Commune),
                Builders<Tache>.Filter.Eq(t => t.EnfantId, enfantId)),
            Builders<Tache>.Filter.Where(t => t.ExecutionFaite < t.ExecutionMax));

        var miseAJour = Builders<Tache>.Update
            .Inc(t => t.ExecutionFaite, 1)
            .Push(t => t.Realisations, realisation)
            .Set(t => t.UpdatedAt, DateTime.UtcNow);

        var options = new FindOneAndUpdateOptions<Tache, Tache>
        {
            ReturnDocument = ReturnDocument.After,                                // la tâche APRÈS l'incrément
            Projection = Builders<Tache>.Projection.Exclude(t => t.Realisations), // inutile de renvoyer l'historique
        };

        var tacheApres = await _context.Taches.FindOneAndUpdateAsync(filtre, miseAJour, options);
        if (tacheApres is null)
        {
            return null; // une condition n'est pas remplie : rien n'a été modifié
        }

        // Étape 2 (option A, décision du 06/10/2026) : verrouillage si la limite est atteinte.
        // Conditionnelle, donc sans effet si la tâche a changé entre-temps (ex. refus du parent).
        if (tacheApres.ExecutionFaite >= tacheApres.ExecutionMax)
        {
            var filtreVerrou = Builders<Tache>.Filter.And(
                Builders<Tache>.Filter.Eq(t => t.Id, tacheId),
                Builders<Tache>.Filter.Eq(t => t.Statut, StatutTache.Disponible),
                Builders<Tache>.Filter.Where(t => t.ExecutionFaite >= t.ExecutionMax));

            await _context.Taches.UpdateOneAsync(filtreVerrou,
                Builders<Tache>.Update.Set(t => t.Statut, StatutTache.Verrouillee));
        }

        return realisation;
    }

    public async Task<Tache?> ObtenirSansHistorique(string tacheId)
    {
        return await _context.Taches
            .Find(t => t.Id == tacheId)
            .Project<Tache>(Builders<Tache>.Projection.Exclude(t => t.Realisations))
            .FirstOrDefaultAsync();
    }
}
