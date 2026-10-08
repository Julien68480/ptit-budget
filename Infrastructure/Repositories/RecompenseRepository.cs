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
}
