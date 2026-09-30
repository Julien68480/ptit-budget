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
}
