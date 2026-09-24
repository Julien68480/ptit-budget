using MongoDB.Driver;
using Domain.Entites;

namespace Infrastructure;

public class MongoDbContext
{
    private readonly IMongoDatabase _database;

    public MongoDbContext(IMongoDatabase database)
    {
        _database = database;
    }

    public IMongoCollection<Enfant> Enfants => _database.GetCollection<Enfant>("enfants");
    public IMongoCollection<Parent> Parents => _database.GetCollection<Parent>("parents");
    public IMongoCollection<Recompense> Recompenses => _database.GetCollection<Recompense>("recompenses");
    public IMongoCollection<Achat> Achats => _database.GetCollection<Achat>("achats");
    public IMongoCollection<Tache> Taches => _database.GetCollection<Tache>("taches");
    public IMongoCollection<Realisation> Realisations => _database.GetCollection<Realisation>("realisations");
    public IMongoCollection<Identifiant> Identifiants => _database.GetCollection<Identifiant>("identifiants");
}