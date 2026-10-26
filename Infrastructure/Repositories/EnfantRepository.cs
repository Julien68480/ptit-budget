using Infrastructure;
using Domain.Entites;
using Application.Interfaces;
using MongoDB.Driver;

namespace Infrastructure.Repositories;


public class EnfantRepository : IEnfantRepository
{
    private readonly MongoDbContext _context;

    public EnfantRepository(MongoDbContext context)
    {
        _context = context;

    }
    public async Task<Enfant?> ObtenirParId(string id)
    {
        return await _context.Enfants.Find(e => e.Id == id).FirstOrDefaultAsync();
    }
    public async Task<bool> TenterCreer(Enfant enfant)
    {
        try
        {
            await _context.Enfants.InsertOneAsync(enfant);
            return true;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // L'index unique sur pseudo a refusé l'insertion. L'exception du driver Mongo s'arrête ici :
            // Application ne voit qu'un « non », sans dépendre de MongoDB.
            return false;
        }
    }

    public async Task<int?> TenterDebiterSolde(string enfantId, int montant)
    {
        // La condition sur le solde est dans le filtre : vérification et débit en une seule opération
        // atomique, le solde ne peut jamais devenir négatif, même avec deux achats simultanés.
        var filtre = Builders<Enfant>.Filter.Where(e => e.Id == enfantId && e.Solde >= montant);
        var miseAJour = Builders<Enfant>.Update.Inc(e => e.Solde, -montant);

        var enfantApres = await _context.Enfants.FindOneAndUpdateAsync(filtre, miseAJour,
            new FindOneAndUpdateOptions<Enfant> { ReturnDocument = ReturnDocument.After });

        return enfantApres?.Solde;
    }

    public async Task<int?> CrediterSolde(string enfantId, int montant)
    {
        // Condition dans le filtre (comme le débit) : le solde ne dépasse jamais int.MaxValue. Sans elle,
        // MongoDB passerait le champ en entier 64 bits, que l'API ne saurait plus relire dans un int.
        var filtre = Builders<Enfant>.Filter.Where(e => e.Id == enfantId && e.Solde <= int.MaxValue - montant);
        var miseAJour = Builders<Enfant>.Update.Inc(e => e.Solde, montant);

        // $inc atomique + ReturnDocument.After : le nouveau solde, sans relire l'enfant.
        var enfantApres = await _context.Enfants.FindOneAndUpdateAsync(filtre, miseAJour,
            new FindOneAndUpdateOptions<Enfant> { ReturnDocument = ReturnDocument.After });

        return enfantApres?.Solde;
    }
}