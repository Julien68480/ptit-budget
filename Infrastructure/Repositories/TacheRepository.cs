using Application.Interfaces;
using Application.Taches;
using Domain;
using Domain.Entites;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Linq; // FirstMatchingElement() : opérateur positionnel $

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

    public async Task<Realisation?> TenterDeclarer(string tacheId, string enfantId, string? cleIdempotence = null)
    {
        // Sous-document : son Id n'est pas généré par le driver, on le crée ici.
        var realisation = new Realisation
        {
            Id = ObjectId.GenerateNewId().ToString(),
            EnfantId = enfantId,
            DateDeclaration = DateTime.UtcNow,
            Statut = StatutRealisation.DeclareeFaite,
            CleIdempotence = cleIdempotence,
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

        // Clé d'idempotence : la déclaration n'est enregistrée que si cet enfant n'a encore aucune
        // réalisation avec cette clé. Dans le même filtre que le reste : deux envois simultanés de la
        // même déclaration ne peuvent pas passer tous les deux.
        if (cleIdempotence is not null)
        {
            filtre = Builders<Tache>.Filter.And(filtre,
                Builders<Tache>.Filter.Not(Builders<Tache>.Filter.ElemMatch(t => t.Realisations,
                    r => r.EnfantId == enfantId && r.CleIdempotence == cleIdempotence)));
        }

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
    // le diagnostic de declarer, quand la déclaration a échoué.
    public async Task<Tache?> ObtenirSansHistorique(string tacheId)
    {
        return await _context.Taches
            .Find(t => t.Id == tacheId)
            .Project<Tache>(Builders<Tache>.Projection.Exclude(t => t.Realisations))
            .FirstOrDefaultAsync();
    }

    public async Task<List<RealisationEnAttente>> ListerRealisationsEnAttente()
    {
        // Agrégation (page 6) : les réalisations sont embarquées dans les tâches, il faut
        // donc les « déplier » pour les filtrer et les trier toutes ensemble.
        // Noms de champs écrits à la main (noms en base, page 6) : protégés par les tests R-02 à R-04.
        var etapes = new[]
        {
            // 1. Ne garder que les tâches qui ont au moins une réalisation en attente
            //    (avant de déplier : évite de déplier l'historique de toutes les tâches)
            new BsonDocument("$match", new BsonDocument("realisations.statut", "DeclareeFaite")),
            // 2. « Déplier » le tableau : une ligne par réalisation
            new BsonDocument("$unwind", "$realisations"),
            // 3. Ne garder que les lignes dont la réalisation est en attente
            new BsonDocument("$match", new BsonDocument("realisations.statut", "DeclareeFaite")),
            // 4. Jointure avec utilisateurs pour récupérer l'enfant
            new BsonDocument("$lookup", new BsonDocument
            {
                { "from", "utilisateurs" },
                { "localField", "realisations.enfant_id" },
                { "foreignField", "_id" },
                { "as", "enfant" },
            }),
            // 5. « enfant » est un tableau d'un élément : on le déplie aussi
            //    (une réalisation d'un enfant inexistant disparaît : on ne supprime jamais d'enfant dans le MVP)
            new BsonDocument("$unwind", "$enfant"),
            // 6. La plus ancienne en premier
            new BsonDocument("$sort", new BsonDocument("realisations.dateDeclaration", 1)),
            // 7. Ne garder que les champs utiles
            new BsonDocument("$project", new BsonDocument
            {
                { "_id", "$realisations._id" },
                { "titre", 1 },
                { "enfantId", "$enfant._id" },
                { "enfantPrenom", "$enfant.prenom" },
                { "dateDeclaration", "$realisations.dateDeclaration" },
            }),
        };

        var documents = await _context.Taches
            .Aggregate(PipelineDefinition<Tache, BsonDocument>.Create(etapes))
            .ToListAsync();

        return documents.Select(d => new RealisationEnAttente(
            d["_id"].AsObjectId.ToString(),
            d["titre"].AsString,
            d["enfantId"].AsObjectId.ToString(),
            d["enfantPrenom"].AsString,
            d["dateDeclaration"].ToUniversalTime())).ToList();
    }

    public async Task<Realisation?> TenterValider(string realisationId, int bonus)
    {
        // Étape 1 : lire la valeur de base de la tâche qui contient cette réalisation.
        // (Hors de l'opération atomique : sans conséquence, la valeur de base ne change pas par l'API.)
        var filtreTache = Builders<Tache>.Filter.ElemMatch(t => t.Realisations, r => r.Id == realisationId);
        var tache = await _context.Taches.Find(filtreTache)
            .Project<Tache>(Builders<Tache>.Projection.Exclude(t => t.Realisations))
            .FirstOrDefaultAsync();
        if (tache is null)
        {
            return null; // réalisation inexistante
        }

        // checked : si valeur de base + bonus dépasse int.MaxValue (valeur de base mal configurée en base),
        // OverflowException (→ 500) au lieu d'un gain négatif silencieux. Rien n'est encore écrit.
        var gainTotal = checked(tache.ValeurBase + bonus);

        // Étape 2, atomique : seulement si la réalisation est ENCORE DeclareeFaite ($elemMatch :
        // les deux conditions sur le MÊME élément du tableau). C'est ce qui empêche le double crédit.
        var filtre = Builders<Tache>.Filter.ElemMatch(t => t.Realisations,
            r => r.Id == realisationId && r.Statut == StatutRealisation.DeclareeFaite);

        // FirstMatchingElement() = opérateur positionnel $ : l'élément qui a satisfait le filtre.
        var miseAJour = Builders<Tache>.Update
            .Set(t => t.Realisations.FirstMatchingElement().Statut, StatutRealisation.Validee)
            .Set(t => t.Realisations.FirstMatchingElement().GainTotal, gainTotal)
            .Set(t => t.UpdatedAt, DateTime.UtcNow);

        var tacheApres = await _context.Taches.FindOneAndUpdateAsync(filtre, miseAJour,
            new FindOneAndUpdateOptions<Tache> { ReturnDocument = ReturnDocument.After });

        return tacheApres?.Realisations.First(r => r.Id == realisationId);
    }

    public async Task AnnulerValidation(string realisationId)
    {
        // Compensation : seulement si la réalisation est ENCORE Validee (rien d'autre ne peut la modifier :
        // une réalisation validée n'est plus modifiable par l'API).
        var filtre = Builders<Tache>.Filter.ElemMatch(t => t.Realisations,
            r => r.Id == realisationId && r.Statut == StatutRealisation.Validee);

        var miseAJour = Builders<Tache>.Update
            .Set(t => t.Realisations.FirstMatchingElement().Statut, StatutRealisation.DeclareeFaite)
            .Set(t => t.Realisations.FirstMatchingElement().GainTotal, null)
            .Set(t => t.UpdatedAt, DateTime.UtcNow);

        await _context.Taches.UpdateOneAsync(filtre, miseAJour);
    }

    public async Task<Realisation?> ObtenirRealisationParCle(string tacheId, string enfantId, string cleIdempotence)
    {
        var filtre = Builders<Tache>.Filter.And(
            Builders<Tache>.Filter.Eq(t => t.Id, tacheId),
            Builders<Tache>.Filter.ElemMatch(t => t.Realisations,
                r => r.EnfantId == enfantId && r.CleIdempotence == cleIdempotence));

        var tache = await _context.Taches.Find(filtre).FirstOrDefaultAsync();
        return tache?.Realisations.First(r => r.EnfantId == enfantId && r.CleIdempotence == cleIdempotence);
    }

    public async Task<StatutRealisation?> ObtenirStatutRealisation(string realisationId)
    {
        var tache = await _context.Taches
            .Find(Builders<Tache>.Filter.ElemMatch(t => t.Realisations, r => r.Id == realisationId))
            .FirstOrDefaultAsync();

        return tache?.Realisations.First(r => r.Id == realisationId).Statut;
    }

    public async Task<Realisation?> TenterRefuser(string realisationId)
    {
        // Étape 1, atomique : seulement si la réalisation est ENCORE DeclareeFaite.
        // Statut de la réalisation ET compteur changent dans la même opération.
        var filtre = Builders<Tache>.Filter.ElemMatch(t => t.Realisations,
            r => r.Id == realisationId && r.Statut == StatutRealisation.DeclareeFaite);

        var miseAJour = Builders<Tache>.Update
            .Set(t => t.Realisations.FirstMatchingElement().Statut, StatutRealisation.Refusee)
            .Inc(t => t.ExecutionFaite, -1)                       // l'exécution refusée ne compte plus
            .Set(t => t.UpdatedAt, DateTime.UtcNow);

        var tacheApres = await _context.Taches.FindOneAndUpdateAsync(filtre, miseAJour,
            new FindOneAndUpdateOptions<Tache> { ReturnDocument = ReturnDocument.After });
        if (tacheApres is null)
        {
            return null; // inexistante ou déjà traitée : rien n'a été modifié
        }

        // Étape 2 (option A, miroir de declarer) : une tâche Verrouillee repassée sous sa limite
        // redevient Disponible. Conditionnelle : sans effet sur une tâche Desactivee, ni si la tâche
        // a changé entre-temps.
        if (tacheApres.Statut == StatutTache.Verrouillee && tacheApres.ExecutionFaite < tacheApres.ExecutionMax)
        {
            var filtreDeverrou = Builders<Tache>.Filter.And(
                Builders<Tache>.Filter.Eq(t => t.Id, tacheApres.Id),
                Builders<Tache>.Filter.Eq(t => t.Statut, StatutTache.Verrouillee),
                Builders<Tache>.Filter.Where(t => t.ExecutionFaite < t.ExecutionMax));

            await _context.Taches.UpdateOneAsync(filtreDeverrou,
                Builders<Tache>.Update.Set(t => t.Statut, StatutTache.Disponible));
        }

        return tacheApres.Realisations.First(r => r.Id == realisationId);
    }
}
