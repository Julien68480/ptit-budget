using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration des routes de TachesController (US1).
/// Les identifiants G-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class TachesTests : TestIntegration
{
    public TachesTests(FabriqueApi fabrique) : base(fabrique) { }

    // ===== GET /tache =====

    [Fact]
    public async Task G01_Lister_AucuneTache_RenvoieListeVide()
    {
        // Arrange : base vide (nettoyage automatique), un enfant quelconque
        var enfantId = NouvelId();
        var client = ClientEnfant(enfantId);

        // Act
        var reponse = await client.GetAsync("/tache");

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var taches = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(taches);
        Assert.Empty(taches);
    }

    [Fact]
    public async Task G02_Lister_RenvoieSesTachesEtLesCommunes_JamaisCellesDUnAutreEnfant()
    {
        // Arrange : une tâche de A (visible, et verrouillée : aucun filtrage par statut),
        // une Commune (visible), une tâche de B (invisible pour A)
        var enfantA = NouvelId();
        var enfantB = NouvelId();
        await Contexte.Taches.InsertManyAsync(new[]
        {
            new Tache { Titre = "Ranger sa chambre", TypeTache = TypeTache.Individuelle, EnfantId = enfantA, Statut = StatutTache.Verrouillee },
            new Tache { Titre = "Mettre la table", TypeTache = TypeTache.Commune },
            new Tache { Titre = "Nourrir le chat", TypeTache = TypeTache.Individuelle, EnfantId = enfantB },
        });

        // Act : A demande sa liste
        var reponse = await ClientEnfant(enfantA).GetAsync("/tache");

        // Assert réponse : exactement les 2 tâches visibles, la verrouillée comprise (ordre non garanti par Mongo, donc trié)
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var taches = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(taches);
        var titres = taches.Select(t => t.GetProperty("titre").GetString()).OrderBy(t => t);
        Assert.Equal(new[] { "Mettre la table", "Ranger sa chambre" }, titres);

        // Assert base : une lecture ne modifie rien
        Assert.Equal(3, await Contexte.Taches.CountDocumentsAsync(FilterDefinition<Tache>.Empty));
    }

    [Fact]
    public async Task G03_Lister_RenvoieLeFormatDuContrat_ChampsExactsEtEnumsEnTexte()
    {
        // Arrange : une tâche de A qui a déjà un historique de 2 réalisations
        var enfantA = NouvelId();
        await Contexte.Taches.InsertOneAsync(new Tache
        {
            Titre = "Ranger sa chambre",
            TypeTache = TypeTache.Individuelle,
            EnfantId = enfantA,
            Realisations = new List<Realisation>
            {
                new() { Id = NouvelId(), EnfantId = enfantA, DateDeclaration = DateTime.UtcNow, Statut = StatutRealisation.Validee },
                new() { Id = NouvelId(), EnfantId = enfantA, DateDeclaration = DateTime.UtcNow, Statut = StatutRealisation.Refusee },
            }
        });

        // Act
        var reponse = await ClientEnfant(enfantA).GetAsync("/tache");

        // Assert : la tâche a exactement les 7 champs du contrat (page 5), rien de plus
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var taches = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(taches);
        var tache = taches.Single();
        var champs = tache.EnumerateObject().Select(p => p.Name).OrderBy(n => n);
        Assert.Equal(
            new[] { "description", "executionFaite", "executionMax", "id", "statut", "titre", "typeTache" },
            champs);

        // Valeurs d'enum en texte, identiques à la page 6 (jamais un nombre)
        Assert.Equal("Disponible", tache.GetProperty("statut").GetString());
        Assert.Equal("Individuelle", tache.GetProperty("typeTache").GetString());
    }

    [Theory]
    [InlineData(null)]     // aucun en-tête X-Enfant-Id
    [InlineData("abc")]    // en-tête présent, mais pas un identifiant valide
    public async Task G05_Lister_SansIdentiteValide_Renvoie400(string? enfantId)
    {
        // Arrange : un client sans en-tête, ou avec un id invalide
        var client = enfantId is null ? Client : ClientEnfant(enfantId);

        // Act
        var reponse = await client.GetAsync("/tache");

        // Assert : 400, au format ProblemDetails (convention de la page 5)
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
    }

    // ===== POST /tache/{id}/declarer =====

    [Fact]
    public async Task D01_Declarer_TacheDisponible_CreeLaRealisationEtIncrementeLeCompteur()
    {
        // Arrange : une tâche de A, limitée à 2 par jour, jamais faite (0/2)
        var enfantA = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, enfantA, executionMax: 2);

        // Act
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{tache.Id}/declarer", null);

        // Assert réponse : 200 + id de la réalisation créée + son statut
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        var realisationId = corps.GetProperty("id").GetString();
        Assert.Equal("DeclareeFaite", corps.GetProperty("statut").GetString());

        // Assert base : compteur 1/2, la tâche reste Disponible, une réalisation de A
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(1, enBase.ExecutionFaite);
        Assert.Equal(StatutTache.Disponible, enBase.Statut);
        var realisation = Assert.Single(enBase.Realisations);
        Assert.Equal(realisationId, realisation.Id);
        Assert.Equal(enfantA, realisation.EnfantId);
        Assert.Equal(StatutRealisation.DeclareeFaite, realisation.Statut);
    }

    [Fact]
    public async Task D02_Declarer_DerniereExecutionAutorisee_VerrouilleLaTache()
    {
        // Arrange : tâche de A déjà déclarée une fois (1/2), en attente de validation
        var enfantA = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, enfantA, executionMax: 2, executionFaite: 1,
            realisations: Realisation(enfantA, StatutRealisation.DeclareeFaite));

        // Act : A déclare une 2e fois, sans attendre la validation du parent
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{tache.Id}/declarer", null);

        // Assert : accepté, compteur 2/2, la tâche passe Verrouillee, 2 réalisations
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(2, enBase.ExecutionFaite);
        Assert.Equal(StatutTache.Verrouillee, enBase.Statut);
        Assert.Equal(2, enBase.Realisations.Count);
    }

    [Fact]
    public async Task D03_Declarer_TacheCommune_VerrouillePourTousALaLimitePartagee()
    {
        // Arrange : tâche Commune limitée à 1 par jour, jamais faite (0/1)
        var enfantA = NouvelId();
        var tache = await InsererTache(TypeTache.Commune, enfantId: null, executionMax: 1);

        // Act
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{tache.Id}/declarer", null);

        // Assert : accepté, compteur partagé 1/1, la tâche est verrouillée pour tous
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(1, enBase.ExecutionFaite);
        Assert.Equal(StatutTache.Verrouillee, enBase.Statut);
        Assert.Equal(enfantA, Assert.Single(enBase.Realisations).EnfantId);
    }

    [Fact]
    public async Task D04_Declarer_TacheInexistante_Renvoie404()
    {
        // Arrange : base vide, un id de tâche qui n'existe pas
        var enfantA = NouvelId();

        // Act
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{NouvelId()}/declarer", null);

        // Assert : 404, et rien n'a été créé en base
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Tâche introuvable");
        Assert.Equal(0, await Contexte.Taches.CountDocumentsAsync(FilterDefinition<Tache>.Empty));
    }

    [Fact]
    public async Task D05_Declarer_TacheIndividuelleDUnAutreEnfant_Renvoie404()
    {
        // Arrange : une tâche Individuelle de B
        var enfantA = NouvelId();
        var enfantB = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, enfantB);

        // Act : A essaie de la déclarer
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{tache.Id}/declarer", null);

        // Assert : 404 (la tâche de B est invisible pour A), tâche inchangée
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Tâche introuvable");
        await AssertTacheInchangee(tache);
    }

    [Fact]
    public async Task D06_Declarer_TacheIndividuelleVerrouillee_Renvoie422LimiteAtteinte()
    {
        // Arrange : tâche de A limitée à 1, déjà déclarée et validée (1/1, Verrouillee)
        var enfantA = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, enfantA, StatutTache.Verrouillee,
            executionMax: 1, executionFaite: 1, realisations: Realisation(enfantA, StatutRealisation.Validee));

        // Act
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{tache.Id}/declarer", null);

        // Assert : 422, tâche inchangée (pas de 2/1, pas de nouvelle réalisation)
        await AssertErreur(reponse, (HttpStatusCode)422, "Limite déjà atteinte");
        await AssertTacheInchangee(tache);
    }

    [Fact]
    public async Task D07_Declarer_TacheCommuneDejaDeclareeParUnAutreEnfant_Renvoie409()
    {
        // Arrange : tâche Commune limitée à 1, déjà déclarée par B (1/1, Verrouillee)
        var enfantA = NouvelId();
        var enfantB = NouvelId();
        var tache = await InsererTache(TypeTache.Commune, enfantId: null, StatutTache.Verrouillee,
            executionMax: 1, executionFaite: 1, realisations: Realisation(enfantB, StatutRealisation.DeclareeFaite));

        // Act : A essaie à son tour
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{tache.Id}/declarer", null);

        // Assert : 409, la tâche reste à B seul
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Cette tâche commune a déjà été déclarée réalisée");
        await AssertTacheInchangee(tache);
    }

    [Fact]
    public async Task D08_Declarer_TacheDesactivee_Renvoie422Indisponible()
    {
        // Arrange : tâche de A mise hors saison par le parent, compteur à 0
        var enfantA = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, enfantA, StatutTache.Desactivee);

        // Act
        var reponse = await ClientEnfant(enfantA).PostAsync($"/tache/{tache.Id}/declarer", null);

        // Assert : 422 (même si le compteur n'est pas au maximum), tâche inchangée
        await AssertErreur(reponse, (HttpStatusCode)422, "Tâche indisponible pour le moment");
        await AssertTacheInchangee(tache);
    }

    [Theory]
    [InlineData("abc", true)]     // id de tâche invalide, enfant valide
    [InlineData(null, false)]     // id de tâche valide, aucun en-tête X-Enfant-Id
    public async Task D09_Declarer_IdentifiantInvalide_Renvoie400(string? idTache, bool avecEnfant)
    {
        // Arrange : une tâche déclarable de A
        var enfantA = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, enfantA);
        var client = avecEnfant ? ClientEnfant(enfantA) : Client;

        // Act
        var reponse = await client.PostAsync($"/tache/{idTache ?? tache.Id}/declarer", null);

        // Assert : 400 ProblemDetails, rien n'a changé
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        await AssertTacheInchangee(tache);
    }

    // ===== Outils propres aux tests de tâches =====

    // Insère une tâche en base (Arrange) et la renvoie avec son Id généré par Mongo.
    private async Task<Tache> InsererTache(TypeTache type, string? enfantId,
        StatutTache statut = StatutTache.Disponible, int executionMax = 1, int executionFaite = 0,
        params Realisation[] realisations)
    {
        var tache = new Tache
        {
            Titre = "Tâche de test", TypeTache = type, EnfantId = enfantId, Statut = statut,
            ExecutionMax = executionMax, ExecutionFaite = executionFaite, Realisations = realisations.ToList(),
        };
        await Contexte.Taches.InsertOneAsync(tache);
        return tache;
    }

    // Réalisation déjà présente dans l'historique (Id renseigné à la main : sous-document).
    private static Realisation Realisation(string enfantId, StatutRealisation statut) => new()
    {
        Id = NouvelId(), EnfantId = enfantId, DateDeclaration = DateTime.UtcNow, Statut = statut,
    };

    private async Task<Tache> RelireTache(string id)
        => await Contexte.Taches.Find(t => t.Id == id).SingleAsync();

    // Vérifie qu'un refus n'a rien modifié : même compteur, même statut, même historique.
    private async Task AssertTacheInchangee(Tache avant)
    {
        var apres = await RelireTache(avant.Id);
        Assert.Equal(avant.ExecutionFaite, apres.ExecutionFaite);
        Assert.Equal(avant.Statut, apres.Statut);
        Assert.Equal(avant.Realisations.Count, apres.Realisations.Count);
    }

    // Vérifie le code HTTP et le message d'une erreur au format ProblemDetails (page 5).
    private static async Task AssertErreur(HttpResponseMessage reponse, HttpStatusCode code, string message)
    {
        Assert.Equal(code, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        var probleme = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(message, probleme.GetProperty("title").GetString());
    }
}
