using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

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
}
