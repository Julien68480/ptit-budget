using Domain.Entites;
using MongoDB.Driver;

namespace Infrastructure;

/// <summary>
/// Point d'accès unique aux 3 collections MongoDB (page Confluence "6 - BDD").
/// Réalisations et achats n'ont pas de collection : ils sont embarqués
/// dans Tache.Realisations et Recompense.Achats.
/// </summary>
public class MongoDbContext
{
    private readonly IMongoDatabase _database;

    public MongoDbContext(IMongoDatabase database)
    {
        _database = database;
    }

    public IMongoCollection<Utilisateur> Utilisateurs => _database.GetCollection<Utilisateur>("utilisateurs");

    // Vue filtrée sur la collection "utilisateurs" : ajoute automatiquement role = "Enfant"
    // à chaque requête, un repository enfant ne peut donc jamais toucher un parent.
    public IMongoCollection<Enfant> Enfants => Utilisateurs.OfType<Enfant>();

    public IMongoCollection<Tache> Taches => _database.GetCollection<Tache>("taches");
    public IMongoCollection<Recompense> Recompenses => _database.GetCollection<Recompense>("recompenses");

    // Index unique sur utilisateurs.pseudo (page 6) : deux comptes ne peuvent jamais avoir le même pseudo,
    // même créés au même instant. Idempotent : recréer un index identique ne fait rien.
    public Task CreerIndexAsync(CancellationToken annulation = default)
        => Utilisateurs.Indexes.CreateOneAsync(new CreateIndexModel<Utilisateur>(
            Builders<Utilisateur>.IndexKeys.Ascending(u => u.Pseudo),
            new CreateIndexOptions { Unique = true, Name = "pseudo_unique" }), cancellationToken: annulation);
}
