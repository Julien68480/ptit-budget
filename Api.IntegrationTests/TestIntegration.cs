using Domain.Entites;
using Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Classe de base de tous les tests d'intégration :
/// - Client : appelle l'API en mémoire (Act) ;
/// - Contexte : accès direct à la base de test (Arrange + vérification de l'état final) ;
/// - vide les 3 collections avant chaque test, pour partir d'un état connu.
/// </summary>
public abstract class TestIntegration : IClassFixture<FabriqueApi>, IAsyncLifetime
{
    protected readonly HttpClient Client;
    
    protected readonly MongoDbContext Contexte;

    protected TestIntegration(FabriqueApi fabrique)
    {
        Client = fabrique.CreateClient();
        // Le même MongoDbContext que celui utilisé par l'API (singleton du DI).
        Contexte = fabrique.Services.GetRequiredService<MongoDbContext>();
    }

    // Appelée par xUnit avant chaque test.
    public async Task InitializeAsync()
    {
        // DeleteMany et non DropDatabase : on vide les documents mais on garde les index.
        await Contexte.Utilisateurs.DeleteManyAsync(Builders<Utilisateur>.Filter.Empty);
        await Contexte.Taches.DeleteManyAsync(Builders<Tache>.Filter.Empty);
        await Contexte.Recompenses.DeleteManyAsync(Builders<Recompense>.Filter.Empty);
    }

    // Appelée par xUnit après chaque test : rien à faire, le nettoyage se fait avant.
    public Task DisposeAsync() => Task.CompletedTask;
}
