using Application.Interfaces;
using Application.Recompenses;
using Domain;
using Domain.Entites;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Linq; // FirstMatchingElement() : opérateur positionnel $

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

    public async Task<Recompense?> ObtenirSansHistorique(string recompenseId)
    {
        return await _context.Recompenses
            .Find(r => r.Id == recompenseId)
            .Project<Recompense>(Builders<Recompense>.Projection.Exclude(r => r.Achats))
            .FirstOrDefaultAsync();
    }

    public async Task<AchatReserve?> TenterReserver(string recompenseId, TypeRecompense type, string enfantId, int prix)
    {
        // Sous-document : son Id n'est pas généré par le driver, on le crée ici.
        var achat = new Achat
        {
            Id = ObjectId.GenerateNewId().ToString(),
            EnfantId = enfantId,
            DateAchat = DateTime.UtcNow,
            PrixPaye = prix,                       // snapshot figé au moment de l'achat
            Statut = StatutAchat.EnAttenteDeValidation,
        };

        // Une seule opération atomique : conditions (Disponible, stock > 0) ET écritures
        // (stock - 1, verrou, ajout de l'achat). Il ne peut pas exister de récompense
        // verrouillée sans achat correspondant, ni deux achats sur le dernier exemplaire.
        FilterDefinition<Recompense> filtre;
        UpdateDefinition<Recompense> miseAJour;

        if (type == TypeRecompense.Commune)
        {
            // Commune : état à la racine, partagé par tous les enfants
            filtre = Builders<Recompense>.Filter.And(
                Builders<Recompense>.Filter.Eq(r => r.Id, recompenseId),
                Builders<Recompense>.Filter.Eq(r => r.TypeRecompense, TypeRecompense.Commune),
                Builders<Recompense>.Filter.Eq(r => r.Statut, StatutRecompense.Disponible),
                Builders<Recompense>.Filter.Gt(r => r.Stock, 0));

            miseAJour = Builders<Recompense>.Update
                .Inc(r => r.Stock, -1)
                .Set(r => r.Statut, StatutRecompense.Verrouillee);
        }
        else
        {
            // Individuelle : l'entrée parEnfant de CET enfant ($elemMatch : les trois conditions
            // sur le même élément), modifiée via l'opérateur positionnel $
            filtre = Builders<Recompense>.Filter.And(
                Builders<Recompense>.Filter.Eq(r => r.Id, recompenseId),
                Builders<Recompense>.Filter.Eq(r => r.TypeRecompense, TypeRecompense.Individuelle),
                Builders<Recompense>.Filter.ElemMatch(r => r.ParEnfant,
                    e => e.EnfantId == enfantId && e.Statut == StatutRecompense.Disponible && e.Stock > 0));

            miseAJour = Builders<Recompense>.Update
                .Inc(r => r.ParEnfant!.FirstMatchingElement().Stock, -1)
                .Set(r => r.ParEnfant!.FirstMatchingElement().Statut, StatutRecompense.Verrouillee);
        }

        miseAJour = miseAJour
            .Push(r => r.Achats, achat)
            .Set(r => r.UpdatedAt, DateTime.UtcNow);

        var options = new FindOneAndUpdateOptions<Recompense, Recompense>
        {
            ReturnDocument = ReturnDocument.After,                                   // l'état APRÈS la réservation
            Projection = Builders<Recompense>.Projection.Exclude(r => r.Achats),     // inutile de renvoyer l'historique
        };

        var apres = await _context.Recompenses.FindOneAndUpdateAsync(filtre, miseAJour, options);
        if (apres is null)
        {
            return null; // une condition n'est pas remplie : rien n'a été modifié
        }

        var stockRestant = type == TypeRecompense.Commune
            ? apres.Stock!.Value
            : apres.ParEnfant!.Single(e => e.EnfantId == enfantId).Stock;

        return new AchatReserve(achat, stockRestant);
    }

    public async Task<Recompense?> ObtenirAvecAchat(string achatId)
    {
        // Projection : seuls les champs utiles au calcul du prix, et dans « achats » uniquement
        // l'élément qui porte cet id ($elemMatch en projection) — l'historique n'est pas transféré.
        var projection = Builders<Recompense>.Projection.Combine(
            Builders<Recompense>.Projection.Include(r => r.TypeRecompense),
            Builders<Recompense>.Projection.Include(r => r.PrixMax),
            Builders<Recompense>.Projection.Include(r => r.TauxAugmentation),
            Builders<Recompense>.Projection.Include(r => r.PrixActuel),
            Builders<Recompense>.Projection.Include(r => r.ParEnfant),
            Builders<Recompense>.Projection.ElemMatch(r => r.Achats, a => a.Id == achatId));

        return await _context.Recompenses
            .Find(Builders<Recompense>.Filter.ElemMatch(r => r.Achats, a => a.Id == achatId))
            .Project<Recompense>(projection)
            .FirstOrDefaultAsync();
    }

    public async Task<bool> TenterValiderAchat(string recompenseId, string achatId, TypeRecompense type, string enfantId, int nouveauPrix)
    {
        // Condition ($elemMatch) : l'achat est ENCORE en attente. Deux validations simultanées :
        // une seule trouve l'achat en attente, l'autre ne modifie rien (prix augmenté une seule fois).
        var filtre = Builders<Recompense>.Filter.And(
            Builders<Recompense>.Filter.Eq(r => r.Id, recompenseId),
            Builders<Recompense>.Filter.ElemMatch(r => r.Achats,
                a => a.Id == achatId && a.Statut == StatutAchat.EnAttenteDeValidation));

        // achats.$ : l'achat qui a satisfait le filtre (opérateur positionnel)
        var miseAJour = Builders<Recompense>.Update
            .Set(r => r.Achats.FirstMatchingElement().Statut, StatutAchat.Validee)
            .Set(r => r.UpdatedAt, DateTime.UtcNow);
        var options = new UpdateOptions();

        if (type == TypeRecompense.Commune)
        {
            // Commune : prix et verrou à la racine
            miseAJour = miseAJour
                .Set(r => r.PrixActuel, nouveauPrix)
                .Set(r => r.Statut, StatutRecompense.Disponible);
        }
        else
        {
            // Individuelle : un SECOND tableau (parEnfant) est modifié dans la même opération.
            // L'opérateur $ est déjà pris par « achats » (le tableau du filtre) : on utilise un filtre
            // de tableau nommé « e » (arrayFilters) → parEnfant.$[e], avec e = l'entrée de l'acheteur.
            miseAJour = miseAJour
                .Set(r => r.ParEnfant!.AllMatchingElements("e").PrixActuel, nouveauPrix)
                .Set(r => r.ParEnfant!.AllMatchingElements("e").Statut, StatutRecompense.Disponible);
            options.ArrayFilters = new[]
            {
                new BsonDocumentArrayFilterDefinition<BsonDocument>(
                    new BsonDocument("e.enfant_id", ObjectId.Parse(enfantId))),
            };
        }

        var resultat = await _context.Recompenses.UpdateOneAsync(filtre, miseAJour, options);
        return resultat.ModifiedCount == 1;
    }

    public async Task<int?> TenterRefuserAchat(string recompenseId, string achatId, TypeRecompense type, string enfantId)
    {
        // Même condition que la validation : l'achat est ENCORE en attente (stock restauré une seule fois).
        var filtre = Builders<Recompense>.Filter.And(
            Builders<Recompense>.Filter.Eq(r => r.Id, recompenseId),
            Builders<Recompense>.Filter.ElemMatch(r => r.Achats,
                a => a.Id == achatId && a.Statut == StatutAchat.EnAttenteDeValidation));

        var miseAJour = Builders<Recompense>.Update
            .Set(r => r.Achats.FirstMatchingElement().Statut, StatutAchat.Refusee)
            .Set(r => r.UpdatedAt, DateTime.UtcNow);

        var options = new FindOneAndUpdateOptions<Recompense, Recompense>
        {
            ReturnDocument = ReturnDocument.After,                                   // pour lire le stock restant
            Projection = Builders<Recompense>.Projection.Exclude(r => r.Achats),     // inutile de renvoyer l'historique
        };

        if (type == TypeRecompense.Commune)
        {
            // Commune : stock et verrou à la racine ; le prix ne change pas en cas de refus (page 3)
            miseAJour = miseAJour
                .Inc(r => r.Stock, 1)
                .Set(r => r.Statut, StatutRecompense.Disponible);
        }
        else
        {
            // Individuelle : entrée de l'acheteur via le filtre de tableau nommé « e » (comme la validation)
            miseAJour = miseAJour
                .Inc(r => r.ParEnfant!.AllMatchingElements("e").Stock, 1)
                .Set(r => r.ParEnfant!.AllMatchingElements("e").Statut, StatutRecompense.Disponible);
            options.ArrayFilters = new[]
            {
                new BsonDocumentArrayFilterDefinition<BsonDocument>(
                    new BsonDocument("e.enfant_id", ObjectId.Parse(enfantId))),
            };
        }

        var apres = await _context.Recompenses.FindOneAndUpdateAsync(filtre, miseAJour, options);
        if (apres is null)
        {
            return null; // l'achat n'est plus en attente (ou n'existe plus) : rien n'a été modifié
        }

        return type == TypeRecompense.Commune
            ? apres.Stock
            : apres.ParEnfant?.Single(e => e.EnfantId == enfantId).Stock;
    }

    public async Task<bool> AnnulerRefusAchat(string recompenseId, string achatId, TypeRecompense type, string enfantId)
    {
        // Miroir de TenterRefuserAchat. Condition : l'achat est ENCORE Refusee, et la récompense (ou l'entrée
        // de l'acheteur) ENCORE Disponible avec du stock, c'est-à-dire telle que le refus l'a laissée.
        // Si un autre enfant l'a achetée entre-temps, on ne touche à rien (false).
        var filtreAchat = Builders<Recompense>.Filter.And(
            Builders<Recompense>.Filter.Eq(r => r.Id, recompenseId),
            Builders<Recompense>.Filter.ElemMatch(r => r.Achats,
                a => a.Id == achatId && a.Statut == StatutAchat.Refusee));

        var miseAJour = Builders<Recompense>.Update
            .Set(r => r.Achats.FirstMatchingElement().Statut, StatutAchat.EnAttenteDeValidation)
            .Set(r => r.UpdatedAt, DateTime.UtcNow);
        var options = new UpdateOptions();
        FilterDefinition<Recompense> filtre;

        if (type == TypeRecompense.Commune)
        {
            filtre = Builders<Recompense>.Filter.And(filtreAchat,
                Builders<Recompense>.Filter.Eq(r => r.Statut, StatutRecompense.Disponible),
                Builders<Recompense>.Filter.Gt(r => r.Stock, 0));
            miseAJour = miseAJour
                .Inc(r => r.Stock, -1)
                .Set(r => r.Statut, StatutRecompense.Verrouillee);
        }
        else
        {
            // Individuelle : l'entrée de l'acheteur doit être Disponible avec du stock ($elemMatch sur parEnfant),
            // puis elle est modifiée via le filtre de tableau nommé « e » (comme le refus).
            filtre = Builders<Recompense>.Filter.And(filtreAchat,
                Builders<Recompense>.Filter.ElemMatch(r => r.ParEnfant,
                    e => e.EnfantId == enfantId && e.Statut == StatutRecompense.Disponible && e.Stock > 0));
            miseAJour = miseAJour
                .Inc(r => r.ParEnfant!.AllMatchingElements("e").Stock, -1)
                .Set(r => r.ParEnfant!.AllMatchingElements("e").Statut, StatutRecompense.Verrouillee);
            options.ArrayFilters = new[]
            {
                new BsonDocumentArrayFilterDefinition<BsonDocument>(
                    new BsonDocument("e.enfant_id", ObjectId.Parse(enfantId))),
            };
        }

        var resultat = await _context.Recompenses.UpdateOneAsync(filtre, miseAJour, options);
        return resultat.ModifiedCount == 1;
    }

    public async Task<List<Recompense>> ListerPourBaisse()
    {
        var filtre = Builders<Recompense>.Filter.Or(
            Builders<Recompense>.Filter.And(
                Builders<Recompense>.Filter.Eq(r => r.TypeRecompense, TypeRecompense.Commune),
                Builders<Recompense>.Filter.Eq(r => r.Statut, StatutRecompense.Disponible)),
            Builders<Recompense>.Filter.ElemMatch(r => r.ParEnfant, e => e.Statut == StatutRecompense.Disponible));

        // Documents complets, achats compris : volume borné (une famille, quelques récompenses).
        return await _context.Recompenses.Find(filtre).ToListAsync();
    }

    public async Task<bool> TenterBaisserPrix(string recompenseId, string? enfantId, int ancienPrix, int nouveauPrix)
    {
        FilterDefinition<Recompense> filtre;
        UpdateDefinition<Recompense> miseAJour;

        if (enfantId is null)
        {
            // Commune : prix à la racine. Conditions : encore Disponible ET prix encore celui qui a été lu
            // (si un achat ou une validation est passé entre-temps, la baisse est simplement ignorée).
            filtre = Builders<Recompense>.Filter.And(
                Builders<Recompense>.Filter.Eq(r => r.Id, recompenseId),
                Builders<Recompense>.Filter.Eq(r => r.Statut, StatutRecompense.Disponible),
                Builders<Recompense>.Filter.Eq(r => r.PrixActuel, ancienPrix));
            miseAJour = Builders<Recompense>.Update.Set(r => r.PrixActuel, nouveauPrix);
        }
        else
        {
            // Individuelle : l'entrée de cet enfant ($elemMatch : les trois conditions sur le même élément),
            // modifiée via l'opérateur positionnel $ (un seul tableau en jeu ici, pas besoin d'arrayFilters).
            filtre = Builders<Recompense>.Filter.And(
                Builders<Recompense>.Filter.Eq(r => r.Id, recompenseId),
                Builders<Recompense>.Filter.ElemMatch(r => r.ParEnfant,
                    e => e.EnfantId == enfantId && e.Statut == StatutRecompense.Disponible && e.PrixActuel == ancienPrix));
            miseAJour = Builders<Recompense>.Update.Set(r => r.ParEnfant!.FirstMatchingElement().PrixActuel, nouveauPrix);
        }

        var resultat = await _context.Recompenses.UpdateOneAsync(filtre, miseAJour.Set(r => r.UpdatedAt, DateTime.UtcNow));
        return resultat.ModifiedCount == 1;
    }

    public async Task<List<AchatEnAttente>> ListerAchatsEnAttente()
    {
        // Agrégation (page 6) : les achats sont embarqués dans les récompenses, il faut
        // donc les « déplier » pour les filtrer et les trier tous ensemble.
        // Même pipeline que ListerRealisationsEnAttente (TacheRepository), appliqué au tableau achats.
        // Noms de champs écrits à la main (noms en base, page 6) : protégés par les tests E-02 à E-04.
        var etapes = new[]
        {
            // 1. Ne garder que les récompenses qui ont au moins un achat en attente
            new BsonDocument("$match", new BsonDocument("achats.statut", "EnAttenteDeValidation")),
            // 2. « Déplier » le tableau : une ligne par achat
            new BsonDocument("$unwind", "$achats"),
            // 3. Ne garder que les lignes dont l'achat est en attente
            new BsonDocument("$match", new BsonDocument("achats.statut", "EnAttenteDeValidation")),
            // 4. Jointure avec utilisateurs pour récupérer l'enfant
            new BsonDocument("$lookup", new BsonDocument
            {
                { "from", "utilisateurs" },
                { "localField", "achats.enfant_id" },
                { "foreignField", "_id" },
                { "as", "enfant" },
            }),
            // 5. « enfant » est un tableau d'un élément : on le déplie aussi
            new BsonDocument("$unwind", "$enfant"),
            // 6. Le plus ancien en premier
            new BsonDocument("$sort", new BsonDocument("achats.dateAchat", 1)),
            // 7. Ne garder que les champs utiles
            new BsonDocument("$project", new BsonDocument
            {
                { "_id", "$achats._id" },
                { "titre", 1 },
                { "enfantId", "$enfant._id" },
                { "enfantPrenom", "$enfant.prenom" },
                { "prixPaye", "$achats.prixPaye" },
                { "dateAchat", "$achats.dateAchat" },
            }),
        };

        var documents = await _context.Recompenses
            .Aggregate(PipelineDefinition<Recompense, BsonDocument>.Create(etapes))
            .ToListAsync();

        return documents.Select(d => new AchatEnAttente(
            d["_id"].AsObjectId.ToString(),
            d["titre"].AsString,
            d["enfantId"].AsObjectId.ToString(),
            d["enfantPrenom"].AsString,
            d["prixPaye"].AsInt32,
            d["dateAchat"].ToUniversalTime())).ToList();
    }
}
