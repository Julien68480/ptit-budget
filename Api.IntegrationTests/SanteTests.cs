using System.Net;

namespace Api.IntegrationTests;

/// <summary>
/// Premier test d'intégration : vérifie que toute la chaîne démarre
/// (FabriqueApi -> API en mémoire -> connexion Mongo de test).
/// "Smoke test"
/// </summary>
public class SanteTests : TestIntegration
{
    public SanteTests(FabriqueApi fabrique) : base(fabrique) { }

    [Fact]
    public async Task Health_RepondOk()
    {
        // Act
        var reponse = await Client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
    }
}
