using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Api.IntegrationTests;

/// <summary>
/// Démarre la vraie API en mémoire pour les tests d'intégration,
/// branchée sur la base Mongo de test (make mongo-test) au lieu de celle de dev.
/// </summary>
public class FabriqueApi : WebApplicationFactory<Program>
{
    // Adresse du Mongo de test : variable d'environnement si elle existe (CI),
    // sinon les valeurs de .env.test.example (port 27018).
    public static readonly string MongoUri =
        Environment.GetEnvironmentVariable("MONGODB_URI_TESTS")
        ?? "mongodb://admin_test:change_me_test@localhost:27018/ptitbudget_test?authSource=admin";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("MONGODB_URI", MongoUri);
    }
}
