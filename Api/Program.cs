using System.Text.Json.Serialization;
using Api.Demarrage;
using Api.Routines;
using Application.Comptes;
using Application.Connexion;
using Application.Recompenses;
using Application.Taches;
using Infrastructure;
using Infrastructure.Securite;
using Infrastructure.Seed;
using Application.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// --- 1. Enregistrement des services ---
builder.Services.AddControllers()                           // active les controllers
    .AddJsonOptions(options =>                              // enums écrits en texte ("Disponible"), pas en nombre (page 5)
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();                 // permet à Swagger de découvrir les routes
builder.Services.AddSwaggerGen(options =>                  // génère la documentation Swagger
{
    // Bouton « Authorize » : on y colle le token obtenu par POST /auth/login ; Swagger l'envoie
    // ensuite dans l'en-tête Authorization: Bearer <token> de chaque requête.
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Token renvoyé par POST /auth/login (coller le token seul, sans le mot « Bearer »).",
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() },
    });
});
builder.Services.AddHealthChecks();                         // service de vérification de l'état de santé
builder.Services.AddProblemDetails(options =>               // erreurs non prévues au format ProblemDetails (page 5)
    options.CustomizeProblemDetails = contexte =>
    {
        // 500 = erreur non prévue (ex. MongoDB injoignable) : message neutre, aucun détail technique
        // (adresse de la base, trace...) n'est renvoyé au client ; l'exception reste dans les logs.
        if (contexte.ProblemDetails.Status == StatusCodes.Status500InternalServerError)
            contexte.ProblemDetails.Title = "Service momentanément indisponible, réessayez plus tard.";
    });
builder.Services.AddInfrastructure(builder.Configuration);  // branche MongoDB (lit MONGODB_URI) sur le DI

// Authentification : à chaque requête, lit « Authorization: Bearer <token> » et vérifie le token
// (paramètres construits par ReglagesJwt, les mêmes qu'à la création). Token absent ou invalide
// → utilisateur anonyme, refusé ensuite par l'autorisation (401).
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<ReglagesJwt>((options, reglages) =>
    {
        options.MapInboundClaims = false;    // garde "sub" et "role" tels quels (sinon renommés en URI XML)
        options.TokenValidationParameters = reglages.ParametresDeValidation();
    });

// Autorisation : FERMÉ PAR DÉFAUT. Toute route sans indication exige un utilisateur authentifié ;
// les rôles sont précisés par [Authorize(Roles = ...)], les exceptions par [AllowAnonymous].
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Limitation des tentatives de login (décisions du 14/10/2026) : au-delà de N essais par minute
// depuis la même adresse IP, 429 avant même d'entrer dans le controller (le mot de passe n'est pas
// vérifié, bcrypt ne tourne pas). Compteur en mémoire : remis à zéro au redémarrage, une seule
// instance de l'API (limite acceptée pour le MVP, page 11). Appliquée au login seul ([EnableRateLimiting]).
var essaisLoginParMinute = int.TryParse(builder.Configuration["LOGIN_ESSAIS_PAR_MINUTE"], out var essais) ? essais : 5;
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("login", contexte => RateLimitPartition.GetFixedWindowLimiter(
        contexte.Connection.RemoteIpAddress?.ToString() ?? "adresse-inconnue",   // un compteur par IP
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = essaisLoginParMinute,
            Window = TimeSpan.FromMinutes(1),   // fenêtre fixe : compteur remis à zéro chaque minute
            QueueLimit = 0,                      // pas de file d'attente : refus immédiat
        }));

    // Refus : 429 au format ProblemDetails, comme les autres erreurs (page 5), et l'en-tête Retry-After
    // (secondes avant la fin de la fenêtre) pour que l'application puisse afficher un compte à rebours.
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (refus, annulation) =>
    {
        if (refus.Lease.TryGetMetadata(MetadataName.RetryAfter, out var attente))
            refus.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(attente.TotalSeconds)).ToString();

        await refus.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = refus.HttpContext,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = "Trop de tentatives, réessayez dans une minute" },
        });
    };
});

builder.Services.AddScoped<ServiceConnexion>();             // cas d'usage du login (étape 9)
builder.Services.AddScoped<ServiceComptes>();               // création des comptes enfants par le parent (étape 9)
builder.Services.AddHostedService<CreationIndexMongo>();    // index unique sur pseudo, créé au démarrage (aussi en Testing)
builder.Services.AddScoped<ServiceTaches>();                // cas d'usage des tâches (US1)
builder.Services.AddScoped<ServiceRealisations>();          // cas d'usage des réalisations, côté parent (US1)
builder.Services.AddScoped<ServiceRecompenses>();           // cas d'usage des récompenses, côté enfant (US2)
builder.Services.AddScoped<ServiceAchats>();                // cas d'usage des achats, côté parent (US2)
builder.Services.AddScoped<ServiceBaissePrix>();            // routine de baisse de prix par inactivité (US2)
if (!builder.Environment.IsEnvironment("Testing"))          // les tests déclenchent la routine par la route
    builder.Services.AddHostedService<RoutineBaissePrix>(); // tâche de fond quotidienne

var app = builder.Build();

// --- 2. Pipeline de traitement des requêtes ---
app.UseExceptionHandler();                                  // en premier : attrape toute exception non prévue → 500 ProblemDetails
app.UseStatusCodePages();                                   // 401 / 403 sans corps → ProblemDetails, comme les autres erreurs (page 5)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();                                       // expose la description JSON de l'API
    app.UseSwaggerUI();                                     // expose la page web Swagger

    // Jeu de données de dev pour les tests manuels (FR403-787) : uniquement en Development,
    // et seulement si la base est vide (jamais en Testing ni en prod).
    using var scope = app.Services.CreateScope();
    var contexte = scope.ServiceProvider.GetRequiredService<MongoDbContext>();
    await JeuDeDonneesDev.InitialiserSiVide(contexte);

    // Mots de passe des comptes de dev, lus dans .env.dev (jamais dans le dépôt) et hachés.
    // Ne remplit que les comptes encore sans mot de passe : une base de dev existante est complétée.
    var manquantes = await JeuDeDonneesDev.CompleterMotsDePasse(
        contexte, scope.ServiceProvider.GetRequiredService<IHacheurMotDePasse>(), app.Configuration);
    foreach (var variable in manquantes)                    // jamais la valeur, seulement le nom
        app.Logger.LogWarning("{Variable} absente de .env.dev : ce compte de dev ne pourra pas se connecter.", variable);
}

if (app.Environment.IsProduction())
{
    // Jeu de données initial de prod (FR403-985) : la famille de démonstration, seulement si la base
    // ne contient encore aucun utilisateur. Mots de passe MDP_PROD_* lus dans .env.prod : s'il en
    // manque un, exception → l'API ne démarre pas (mieux qu'une prod où personne ne peut se connecter).
    using var scope = app.Services.CreateScope();
    await JeuDeDonneesProd.InitialiserSiVide(
        scope.ServiceProvider.GetRequiredService<MongoDbContext>(),
        scope.ServiceProvider.GetRequiredService<IHacheurMotDePasse>(),
        app.Configuration);
}

app.UseHttpsRedirection();                                  // redirige HTTP vers HTTPS
app.UseRateLimiter();                                       // 0. trop d'essais ? (seulement les routes marquées [EnableRateLimiting])
app.UseAuthentication();                                   // 1. qui appelle ? (lit et vérifie le token)
app.UseAuthorization();                                    // 2. a-t-il le droit ? (rôle) — toujours APRÈS l'authentification
app.MapControllers();                                       // construit la table de routage depuis les controllers
app.MapHealthChecks("/health").AllowAnonymous();                             // endpoint utilisé par le healthcheck Docker

app.Run();

// Rend la classe Program accessible au projet de tests d'intégration
// (WebApplicationFactory<Program>). Aucun effet sur le fonctionnement de l'API.
public partial class Program { }
