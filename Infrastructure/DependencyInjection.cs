using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Application.Interfaces;
using Infrastructure.Repositories;
using Infrastructure.Mapping;
using Infrastructure.Securite;

namespace Infrastructure;

/// <summary>
/// Point d'entrée unique pour brancher l'Infrastructure (ici : Mongo) sur le
/// conteneur d'injection de dépendances de l'Api.
///
/// La chaîne de connexion vient de la variable d'environnement MONGODB_URI,
/// injectée par docker-compose.yml dans le service "api" (voir la ligne
/// "MONGODB_URI: mongodb://...@mongo:27017/..." dans docker-compose.yml).
/// ASP.NET Core expose automatiquement toutes les variables d'environnement
/// du conteneur via IConfiguration, donc configuration["MONGODB_URI"] la lit
/// sans configuration supplémentaire.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Mapping C# <-> BSON (noms de champs page 6, discriminant role...) :
        // doit être en place avant toute lecture/écriture en base.
        MongoMapping.Configurer();

        var connectionString = configuration["MONGODB_URI"]
            ?? throw new InvalidOperationException(
                "La variable d'environnement MONGODB_URI est manquante. " +
                "Vérifie que le service 'api' de docker-compose.yml la définit bien.");

        var mongoUrl = MongoUrl.Create(connectionString);
        var databaseName = mongoUrl.DatabaseName
            ?? throw new InvalidOperationException(
                "MONGODB_URI ne précise aucun nom de base (attendu : mongodb://user:pass@mongo:27017/NOM_DB?...).");

        // IMongoClient gère en interne un pool de connexions vers Mongo :
        // un seul client pour toute la durée de vie de l'Api (Singleton),
        // jamais un par requête.
        services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoUrl));

        // IMongoDatabase est une "vue" légère sur une base précise, dérivée
        // du client : elle aussi peut rester Singleton.
        services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(databaseName));

        services.AddSingleton<MongoDbContext>();

        services.AddScoped<IEnfantRepository, EnfantRepository>();
        services.AddScoped<ITacheRepository, TacheRepository>();
        services.AddScoped<IRecompenseRepository, RecompenseRepository>();

        services.AddScoped<IUtilisateurRepository, UtilisateurRepository>();

        // Hacheur sans état : une seule instance suffit pour toute l'application.
        services.AddSingleton<IHacheurMotDePasse, HacheurMotDePasse>();

        // JWT : réglages lus comme MONGODB_URI. On refuse de démarrer sans clé, ou avec une clé
        // trop courte (HS256 exige au moins 32 octets) : jamais d'API qui signe avec une clé faible.
        var cleJwt = configuration["JWT_CLE"];
        if (string.IsNullOrWhiteSpace(cleJwt) || System.Text.Encoding.UTF8.GetByteCount(cleJwt) < 32)
            throw new InvalidOperationException(
                "La variable d'environnement JWT_CLE est manquante ou trop courte (32 octets minimum). " +
                "Génère-en une avec : openssl rand -base64 48");
        var reglagesJwt = new ReglagesJwt(
            cleJwt,
            configuration["JWT_EMETTEUR"] ?? throw new InvalidOperationException("La variable d'environnement JWT_EMETTEUR est manquante."),
            configuration["JWT_AUDIENCE"] ?? throw new InvalidOperationException("La variable d'environnement JWT_AUDIENCE est manquante."));
        services.AddSingleton(reglagesJwt);
        services.AddSingleton<IGenerateurToken, GenerateurJwt>();

        return services;
    }
}
