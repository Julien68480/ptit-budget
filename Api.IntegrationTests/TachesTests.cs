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
}
