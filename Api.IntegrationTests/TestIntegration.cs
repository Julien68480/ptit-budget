using Domain.Entites;
using Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Classe de base de tous les tests d'intégration :
/// - Client : appelle l'API en mémoire (Act) ;
/// - Contexte : accès direct à la base de test (Arrange + vérification de l'état final) ;
/// - ClientEnfant / NouvelId : outils qui cachent les détails techniques susceptibles de changer ;
/// - vide les 3 collections avant chaque test, pour partir d'un état connu.
/// </summary>
public abstract class TestIntegration : IClassFixture<FabriqueApi>, IAsyncLifetime
{
    protected readonly HttpClient Client;
    
    protected readonly MongoDbContext Contexte;

    private readonly FabriqueApi _fabrique;

    protected TestIntegration(FabriqueApi fabrique)
    {
        _fabrique = fabrique;
        Client = fabrique.CreateClient();
        // Le même MongoDbContext que celui utilisé par l'API (singleton du DI).
        Contexte = fabrique.Services.GetRequiredService<MongoDbContext>();
    }

    // Client HTTP « en tant que cet enfant ».
    // Aujourd'hui : en-tête temporaire X-Enfant-Id. Après l'authentification : un token.
    // Seule cette méthode changera, pas les tests qui l'utilisent.
    protected HttpClient ClientEnfant(string enfantId)
    {
        var client = _fabrique.CreateClient();
        client.DefaultRequestHeaders.Add("X-Enfant-Id", enfantId);
        return client;
    }

    // Fabrique un identifiant au format attendu par la base.
    // Si le format change un jour, seule cette méthode est à modifier.
    protected static string NouvelId() => ObjectId.GenerateNewId().ToString();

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
