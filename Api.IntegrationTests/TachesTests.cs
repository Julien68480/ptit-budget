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
        // Arrange : une tâche de A (visible), une Commune (visible), une tâche de B (invisible pour A)
        var enfantA = NouvelId();
        var enfantB = NouvelId();
        await Contexte.Taches.InsertManyAsync(new[]
        {
            new Tache { Titre = "Ranger sa chambre", TypeTache = TypeTache.Individuelle, EnfantId = enfantA },
            new Tache { Titre = "Mettre la table", TypeTache = TypeTache.Commune },
            new Tache { Titre = "Nourrir le chat", TypeTache = TypeTache.Individuelle, EnfantId = enfantB },
        });

        // Act : A demande sa liste
        var reponse = await ClientEnfant(enfantA).GetAsync("/tache");

        // Assert réponse : exactement les 2 tâches visibles (ordre non garanti par Mongo, donc trié)
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var taches = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(taches);
        var titres = taches.Select(t => t.GetProperty("titre").GetString()).OrderBy(t => t);
        Assert.Equal(new[] { "Mettre la table", "Ranger sa chambre" }, titres);

        // Assert base : une lecture ne modifie rien
        Assert.Equal(3, await Contexte.Taches.CountDocumentsAsync(FilterDefinition<Tache>.Empty));
    }
}
