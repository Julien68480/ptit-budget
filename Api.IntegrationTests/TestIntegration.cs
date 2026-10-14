using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Application.Interfaces;
using Domain;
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
    // Client anonyme : sans token (login, /health, et tests de refus 401).
    protected readonly HttpClient Client;

    // Client « en tant que parent » : token Parent valide (routes de validation, routine de prix).
    protected readonly HttpClient ClientParent;

    protected readonly MongoDbContext Contexte;

    private readonly FabriqueApi _fabrique;

    protected TestIntegration(FabriqueApi fabrique)
    {
        _fabrique = fabrique;
        Client = fabrique.CreateClient();
        ClientParent = ClientAvecToken(JetonsDeTest.Creer(NouvelId(), "Parent"));
        // Le même MongoDbContext que celui utilisé par l'API (singleton du DI).
        Contexte = fabrique.Services.GetRequiredService<MongoDbContext>();
    }

    // Client HTTP « en tant que cet enfant » : un token Enfant signé avec la clé de test,
    // dont le sub est cet id (avant l'authentification : en-tête provisoire X-Enfant-Id).
    // Seule cette méthode a changé, pas les tests qui l'utilisent.
    protected HttpClient ClientEnfant(string enfantId)
        => ClientAvecToken(JetonsDeTest.Creer(enfantId, "Enfant"));

    // Client HTTP qui présente ce token (en-tête Authorization: Bearer).
    protected HttpClient ClientAvecToken(string token)
    {
        var client = _fabrique.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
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

    // ===== Outils d'Arrange et d'Assert partagés (tâches, réalisations, enfants) =====

    // Insère une tâche en base (Arrange) et la renvoie avec son Id généré par Mongo.
    protected async Task<Tache> InsererTache(TypeTache type, string? enfantId,
        StatutTache statut = StatutTache.Disponible, int executionMax = 1, int executionFaite = 0,
        string titre = "Tâche de test", int valeurBase = 0, params Realisation[] realisations)
    {
        var tache = new Tache
        {
            Titre = titre, TypeTache = type, EnfantId = enfantId, Statut = statut,
            ExecutionMax = executionMax, ExecutionFaite = executionFaite, ValeurBase = valeurBase,
            Realisations = realisations.ToList(),
        };
        await Contexte.Taches.InsertOneAsync(tache);
        return tache;
    }

    // Réalisation déjà présente dans l'historique (Id renseigné à la main : sous-document).
    protected static Realisation Realisation(string enfantId, StatutRealisation statut, DateTime? dateDeclaration = null) => new()
    {
        Id = NouvelId(), EnfantId = enfantId, DateDeclaration = dateDeclaration ?? DateTime.UtcNow, Statut = statut,
    };

    // Insère un enfant en base (Arrange) et le renvoie avec son Id généré par Mongo.
    protected async Task<Enfant> InsererEnfant(string prenom, int solde = 0)
    {
        var enfant = new Enfant { Pseudo = prenom.ToLowerInvariant(), Prenom = prenom, Nom = "Test", Solde = solde };
        await Contexte.Enfants.InsertOneAsync(enfant);
        return enfant;
    }

    // Le vrai hacheur de l'API (singleton du DI) : pour préparer un compte ou vérifier une empreinte.
    protected IHacheurMotDePasse Hacheur => _fabrique.Services.GetRequiredService<IHacheurMotDePasse>();

    // Insère un utilisateur qui peut se connecter (Arrange) : le mot de passe est haché
    // par le vrai hacheur de l'API, comme le fera POST /enfant. Jamais de hash écrit à la main.
    protected async Task<Utilisateur> InsererUtilisateur(Role role, string pseudo, string mdp)
    {
        Utilisateur utilisateur = role == Role.Parent ? new Parent() : new Enfant();
        utilisateur.Pseudo = pseudo;
        utilisateur.Mdp = Hacheur.Hacher(mdp);
        utilisateur.Nom = "Test";
        utilisateur.Prenom = pseudo;
        await Contexte.Utilisateurs.InsertOneAsync(utilisateur);
        return utilisateur;
    }

    // Insère une récompense Commune en base (Arrange) : prix, stock et statut à la racine.
    protected async Task<Recompense> InsererRecompenseCommune(string titre = "Récompense de test",
        int prixActuel = 20, int stock = 1, StatutRecompense statut = StatutRecompense.Disponible, params Achat[] achats)
    {
        var recompense = new Recompense
        {
            Titre = titre, TypeRecompense = TypeRecompense.Commune,
            PrixActuel = prixActuel, Stock = stock, Statut = statut,
            Achats = achats.ToList(),
        };
        await Contexte.Recompenses.InsertOneAsync(recompense);
        return recompense;
    }

    // Insère une récompense Individuelle en base (Arrange) : un état (prix, stock, statut) par enfant.
    protected async Task<Recompense> InsererRecompenseIndividuelle(string titre, params EtatRecompenseEnfant[] parEnfant)
    {
        var recompense = new Recompense
        {
            Titre = titre, TypeRecompense = TypeRecompense.Individuelle,
            ParEnfant = parEnfant.ToList(),
        };
        await Contexte.Recompenses.InsertOneAsync(recompense);
        return recompense;
    }

    // État d'une récompense Individuelle pour un enfant (élément de parEnfant).
    protected static EtatRecompenseEnfant EtatPour(string enfantId, int prixActuel = 20, int stock = 1,
        StatutRecompense statut = StatutRecompense.Disponible) => new()
    {
        EnfantId = enfantId, PrixActuel = prixActuel, Stock = stock, Statut = statut,
    };

    // Achat déjà présent dans l'historique (Id renseigné à la main : sous-document).
    protected static Achat Achat(string enfantId, int prixPaye, StatutAchat statut = StatutAchat.EnAttenteDeValidation) => new()
    {
        Id = NouvelId(), EnfantId = enfantId, DateAchat = DateTime.UtcNow, PrixPaye = prixPaye, Statut = statut,
    };

    protected async Task<Recompense> RelireRecompense(string id)
        => await Contexte.Recompenses.Find(r => r.Id == id).SingleAsync();

    // Vérifie qu'un achat refusé n'a rien modifié : stock, statut, état par enfant et historique.
    protected async Task AssertRecompenseInchangee(Recompense avant)
    {
        var apres = await RelireRecompense(avant.Id);
        Assert.Equal(avant.Stock, apres.Stock);
        Assert.Equal(avant.Statut, apres.Statut);
        Assert.Equal(avant.PrixActuel, apres.PrixActuel);
        Assert.Equal(
            avant.ParEnfant?.Select(e => (e.EnfantId, e.Stock, e.PrixActuel, e.Statut)),
            apres.ParEnfant?.Select(e => (e.EnfantId, e.Stock, e.PrixActuel, e.Statut)));
        Assert.Equal(avant.Achats.Count, apres.Achats.Count);
    }

    protected async Task<Tache> RelireTache(string id)
        => await Contexte.Taches.Find(t => t.Id == id).SingleAsync();

    protected async Task<Enfant> RelireEnfant(string id)
        => await Contexte.Enfants.Find(e => e.Id == id).SingleAsync();

    // Vérifie qu'un refus n'a rien modifié : même compteur, même statut, même historique.
    protected async Task AssertTacheInchangee(Tache avant)
    {
        var apres = await RelireTache(avant.Id);
        Assert.Equal(avant.ExecutionFaite, apres.ExecutionFaite);
        Assert.Equal(avant.Statut, apres.Statut);
        Assert.Equal(avant.Realisations.Count, apres.Realisations.Count);
    }

    // Vérifie le code HTTP et le message d'une erreur au format ProblemDetails (page 5).
    protected static async Task AssertErreur(HttpResponseMessage reponse, HttpStatusCode code, string message)
    {
        Assert.Equal(code, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        var probleme = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(message, probleme.GetProperty("title").GetString());
    }
}
