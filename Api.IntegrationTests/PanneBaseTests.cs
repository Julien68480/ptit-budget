using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MongoDB.Bson;

namespace Api.IntegrationTests;

/// <summary>
/// Tests de robustesse : comportement de l'API quand MongoDB est injoignable.
/// N'hérite PAS de TestIntegration : son nettoyage avant chaque test a besoin de la base.
/// Les identifiants P-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class PanneBaseTests : IClassFixture<FabriqueApiSansBase>
{
    private readonly FabriqueApiSansBase _fabrique;

    public PanneBaseTests(FabriqueApiSansBase fabrique)
    {
        _fabrique = fabrique;
    }

    [Fact]
    public async Task P01_BaseInjoignable_Renvoie500ProblemDetailsSansDetailTechnique()
    {
        // Arrange : une requête valide (token Enfant correct), mais la base ne répond pas
        var client = _fabrique.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", JetonsDeTest.Creer(ObjectId.GenerateNewId().ToString(), "Enfant"));

        // Act
        var reponse = await client.GetAsync("/tache");

        // Assert : 500 au format ProblemDetails (convention de la page 5), message neutre
        Assert.Equal(HttpStatusCode.InternalServerError, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        var corps = await reponse.Content.ReadAsStringAsync();
        var probleme = JsonDocument.Parse(corps).RootElement;
        Assert.Equal(500, probleme.GetProperty("status").GetInt32());
        Assert.Equal("Service momentanément indisponible, réessayez plus tard.", probleme.GetProperty("title").GetString());

        // Aucun détail technique ne fuite vers le client (adresse de la base, type d'exception, trace)
        Assert.DoesNotContain("localhost", corps);
        Assert.DoesNotContain("Mongo", corps);
        Assert.DoesNotContain("Exception", corps);
    }
}
