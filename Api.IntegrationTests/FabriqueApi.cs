using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MongoDB.Driver;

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

    // Adresse utilisée par CETTE fabrique : la base de test, sauf dans une fabrique
    // dérivée qui simule une panne (FabriqueApiSansBase).
    protected virtual string UriMongo => MongoUri;

    // Réglages JWT des tests : valeurs FICTIVES, connues des tests pour vérifier les tokens.
    // La vraie clé vit dans .env (jamais commité). HS256 exige une clé d'au moins 32 octets.
    public const string JwtCle = "cle-fictive-reservee-aux-tests-0123456789abcdef";
    public const string JwtEmetteur = "ptit-budget-api";
    public const string JwtAudience = "ptit-budget-app";

    // Limite des tentatives de login : très haute ici, car en test toutes les requêtes arrivent
    // de la même « adresse » et les tests du login se connectent bien plus de 5 fois par minute.
    // Les 429 sont testés avec une fabrique dédiée qui la redescend (FabriqueApiLoginLimite).
    protected virtual int EssaisLoginParMinute => 100_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Garde-fou : les tests vident les collections avant chaque test, on refuse
        // donc de démarrer sur une base qui n'est pas clairement une base de test.
        var nomBase = MongoUrl.Create(UriMongo).DatabaseName;
        if (nomBase is null || !nomBase.EndsWith("_test"))
        {
            throw new InvalidOperationException(
                $"Base « {nomBase} » refusée : le nom d'une base de test doit se terminer par « _test ».");
        }

        builder.UseEnvironment("Testing");
        builder.UseSetting("MONGODB_URI", UriMongo);
        builder.UseSetting("JWT_CLE", JwtCle);
        builder.UseSetting("JWT_EMETTEUR", JwtEmetteur);
        builder.UseSetting("JWT_AUDIENCE", JwtAudience);
        builder.UseSetting("LOGIN_ESSAIS_PAR_MINUTE", EssaisLoginParMinute.ToString());
    }
}
