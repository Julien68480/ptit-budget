using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Domain;

namespace Api.IntegrationTests;

/// <summary>
/// Tests de la limitation des tentatives de login (étape 9) : au-delà de N essais par minute
/// depuis la même adresse IP, POST /auth/login répond 429 avant même de vérifier le mot de passe.
/// Décisions du 14/10/2026 : comptage par IP, limiteur intégré à .NET, fenêtre fixe d'une minute.
/// Les identifiants T-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class TentativesTests : TestIntegration
{
    private const string MessageTropDeTentatives = "Trop de tentatives, réessayez dans une minute";

    public TentativesTests(FabriqueApi fabrique) : base(fabrique) { }

    private static Task<HttpResponseMessage> SeConnecter(HttpClient client, string pseudo, string mdp)
        => client.PostAsJsonAsync("/auth/login", new { pseudo, mdp });

    // Épuise la limite avec des essais ratés, et vérifie qu'ils ont tous été traités normalement.
    private static async Task EpuiserLaLimite(HttpClient client)
    {
        for (var essai = 1; essai <= FabriqueApiLoginLimite.Limite; essai++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await SeConnecter(client, "arya", "mauvais1")).StatusCode);
    }

    [Fact]
    public async Task T01_Login_AuDelaDeLaLimite_Renvoie429AvecRetryAfter()
    {
        // Arrange : une API neuve (compteur à zéro), un compte existant
        await using var fabrique = new FabriqueApiLoginLimite();
        var client = fabrique.CreateClient();
        await InsererUtilisateur(Role.Enfant, "arya", "chat1234");

        // Act : les 3 premiers essais passent (401, mauvais mot de passe), le 4e est bloqué
        await EpuiserLaLimite(client);
        var reponse = await SeConnecter(client, "arya", "mauvais1");

        // Assert : 429 ProblemDetails, et le client sait combien de secondes attendre
        await AssertErreur(reponse, HttpStatusCode.TooManyRequests, MessageTropDeTentatives);
        var attente = reponse.Headers.RetryAfter?.Delta;
        Assert.NotNull(attente);
        Assert.InRange(attente.Value.TotalSeconds, 1, 60);
    }

    [Fact]
    public async Task T02_Login_BonMotDePasseAuDelaDeLaLimite_EstAussiBloque()
    {
        // Arrange
        await using var fabrique = new FabriqueApiLoginLimite();
        var client = fabrique.CreateClient();
        await InsererUtilisateur(Role.Enfant, "arya", "chat1234");
        await EpuiserLaLimite(client);

        // Act : le BON mot de passe, une fois la limite atteinte
        var reponse = await SeConnecter(client, "arya", "chat1234");

        // Assert : bloqué avant toute vérification. Sinon, un attaquant reconnaîtrait le bon
        // mot de passe à la seule réponse qui n'est pas un 429.
        await AssertErreur(reponse, HttpStatusCode.TooManyRequests, MessageTropDeTentatives);
    }

    [Fact]
    public async Task T03_LimiteDuLoginAtteinte_LesAutresRoutesRestentAccessibles()
    {
        // Arrange : limite du login épuisée
        await using var fabrique = new FabriqueApiLoginLimite();
        var client = fabrique.CreateClient();
        await EpuiserLaLimite(client);

        // Act : plus d'appels que la limite sur une route protégée, avec un token valide
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", JetonsDeTest.Creer(NouvelId(), "Enfant"));
        var codes = new List<HttpStatusCode>();
        for (var appel = 0; appel <= FabriqueApiLoginLimite.Limite; appel++)
            codes.Add((await client.GetAsync("/tache")).StatusCode);

        // Assert : la limite ne concerne que le login (un enfant connecté n'est jamais freiné)
        Assert.All(codes, code => Assert.Equal(HttpStatusCode.OK, code));
    }
}
