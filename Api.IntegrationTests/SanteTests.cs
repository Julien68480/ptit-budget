using System.Net;

namespace Api.IntegrationTests;

/// <summary>
/// Premier test d'intégration : vérifie que toute la chaîne démarre
/// (FabriqueApi -> API en mémoire -> connexion Mongo de test).
/// "Smoke test"
/// </summary>
public class SanteTests : IClassFixture<FabriqueApi>
{
    private readonly HttpClient _client;

    public SanteTests(FabriqueApi fabrique)
    {
        _client = fabrique.CreateClient();
    }

    [Fact]
    public async Task Health_RepondOk()
    {
        // Act
        var reponse = await _client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
    }
}
