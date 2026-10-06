using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration des routes de RealisationsController (US1, côté parent).
/// Les identifiants R-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class RealisationsTests : TestIntegration
{
    public RealisationsTests(FabriqueApi fabrique) : base(fabrique) { }

    // ===== GET /realisation/en-attente =====

    [Fact]
    public async Task R01_ListerEnAttente_AucuneRealisation_RenvoieListeVide()
    {
        // Arrange : une tâche sans aucune réalisation
        await InsererTache(TypeTache.Commune, enfantId: null);

        // Act (route Parent : pas d'identité avant l'authentification)
        var reponse = await Client.GetAsync("/realisation/en-attente");

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        Assert.Empty(realisations);
    }

    [Fact]
    public async Task R02_ListerEnAttente_RenvoieUniquementLesDeclareeFaite_DeTousLesEnfants()
    {
        // Arrange : 2 enfants, 2 tâches, 5 réalisations dont 3 en attente (2 sur la même tâche)
        var lea = await InsererEnfant("Léa");
        var tom = await InsererEnfant("Tom");
        var attenteLea = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var attenteTom1 = Realisation(tom.Id, StatutRealisation.DeclareeFaite);
        var attenteTom2 = Realisation(tom.Id, StatutRealisation.DeclareeFaite);
        await InsererTache(TypeTache.Individuelle, lea.Id, executionMax: 3, executionFaite: 2,
            realisations: new[] { attenteLea, Realisation(lea.Id, StatutRealisation.Validee) });
        await InsererTache(TypeTache.Commune, enfantId: null, executionMax: 3, executionFaite: 3,
            realisations: new[] { attenteTom1, Realisation(lea.Id, StatutRealisation.Refusee), attenteTom2 });

        // Act
        var reponse = await Client.GetAsync("/realisation/en-attente");

        // Assert : exactement les 3 réalisations DeclareeFaite, jamais les Validee ni les Refusee
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        var ids = realisations.Select(r => r.GetProperty("id").GetString()).OrderBy(id => id);
        Assert.Equal(new[] { attenteLea.Id, attenteTom1.Id, attenteTom2.Id }.OrderBy(id => id), ids);
    }

    [Fact]
    public async Task R03_ListerEnAttente_RenvoieLeFormatDuContrat()
    {
        // Arrange : une réalisation en attente de Léa sur « Ranger sa chambre »
        var lea = await InsererEnfant("Léa");
        var attente = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        await InsererTache(TypeTache.Individuelle, lea.Id, titre: "Ranger sa chambre", realisations: attente);

        // Act
        var reponse = await Client.GetAsync("/realisation/en-attente");

        // Assert : { id, titre, enfant: { id, prenom }, dateDeclaration }, rien de plus
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        var r = realisations.Single();
        Assert.Equal(new[] { "dateDeclaration", "enfant", "id", "titre" },
            r.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(attente.Id, r.GetProperty("id").GetString());          // l'id à envoyer à valider
        Assert.Equal("Ranger sa chambre", r.GetProperty("titre").GetString()); // titre de la tâche
        var enfant = r.GetProperty("enfant");
        Assert.Equal(new[] { "id", "prenom" }, enfant.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(lea.Id, enfant.GetProperty("id").GetString());
        Assert.Equal("Léa", enfant.GetProperty("prenom").GetString());
        Assert.True(r.GetProperty("dateDeclaration").TryGetDateTime(out _));
    }

    [Fact]
    public async Task R04_ListerEnAttente_TrieDeLaPlusAncienneALaPlusRecente()
    {
        // Arrange : 3 réalisations en attente, insérées dans le désordre, sur 2 tâches
        var lea = await InsererEnfant("Léa");
        var maintenant = DateTime.UtcNow;
        var ilYa1Jour = Realisation(lea.Id, StatutRealisation.DeclareeFaite, maintenant.AddDays(-1));
        var ilYa3Jours = Realisation(lea.Id, StatutRealisation.DeclareeFaite, maintenant.AddDays(-3));
        var ilYa2Jours = Realisation(lea.Id, StatutRealisation.DeclareeFaite, maintenant.AddDays(-2));
        await InsererTache(TypeTache.Individuelle, lea.Id, executionMax: 5, executionFaite: 2,
            realisations: new[] { ilYa1Jour, ilYa3Jours });
        await InsererTache(TypeTache.Commune, enfantId: null, executionMax: 5, executionFaite: 1,
            realisations: ilYa2Jours);

        // Act
        var reponse = await Client.GetAsync("/realisation/en-attente");

        // Assert : la plus ancienne en premier, quel que soit l'ordre en base
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        Assert.Equal(new[] { ilYa3Jours.Id, ilYa2Jours.Id, ilYa1Jour.Id },
            realisations.Select(r => r.GetProperty("id").GetString()));
    }
}
