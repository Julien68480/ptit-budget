using System.Net;
using System.Net.Http.Json;
using Domain;
using Domain.Entites;

namespace Api.IntegrationTests;

/// <summary>
/// Tests de sécurité transverses (étape 9) : toutes les routes protégées refusent un appel sans
/// token valide (401) ou avec le mauvais rôle (403), et un refus ne modifie jamais la base.
/// Les identifiants Z-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class SecuriteTests : TestIntegration
{
    public SecuriteTests(FabriqueApi fabrique) : base(fabrique) { }

    // Id valide mais inexistant : si la sécurité laissait passer, la route répondrait 404, pas 401/403.
    private static readonly string IdQuelconque = MongoDB.Bson.ObjectId.GenerateNewId().ToString();

    // TOUTES les routes protégées (12), avec le rôle qu'elles exigent (page 5).
    // Une route ajoutée à l'API doit être ajoutée ici : elle hérite alors de tous les tests Z-xx.
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET",  "/tache", "Enfant" },
        { "POST", $"/tache/{IdQuelconque}/declarer", "Enfant" },
        { "GET",  "/recompense", "Enfant" },
        { "POST", $"/recompense/{IdQuelconque}/acheter", "Enfant" },
        { "GET",  "/realisation/en-attente", "Parent" },
        { "POST", $"/realisation/{IdQuelconque}/valider", "Parent" },
        { "POST", $"/realisation/{IdQuelconque}/refuser", "Parent" },
        { "GET",  "/achat/en-attente", "Parent" },
        { "POST", $"/achat/{IdQuelconque}/valider", "Parent" },
        { "POST", $"/achat/{IdQuelconque}/refuser", "Parent" },
        { "POST", "/recompense/baisse-inactivite", "Parent" },
        { "POST", "/enfant", "Parent" },
    };

    private static Task<HttpResponseMessage> Appeler(HttpClient client, string methode, string url)
        => client.SendAsync(new HttpRequestMessage(new HttpMethod(methode), url));

    private static void AssertRefus(HttpResponseMessage reponse, HttpStatusCode code)
    {
        Assert.Equal(code, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Z01_SansToken_Renvoie401(string methode, string url, string role)
    {
        _ = role;
        AssertRefus(await Appeler(Client, methode, url), HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Z02_MauvaisRole_Renvoie403(string methode, string url, string role)
    {
        // Arrange : un token VALIDE, mais du rôle opposé à celui que la route exige
        var autreRole = role == "Parent" ? "Enfant" : "Parent";
        var client = ClientAvecToken(JetonsDeTest.Creer(NouvelId(), autreRole));

        // Act + Assert : authentifié mais pas autorisé
        AssertRefus(await Appeler(client, methode, url), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Z03_TokenModifie_EnfantQuiSeDitParent_Renvoie401()
    {
        // Arrange : un vrai token Enfant dont on remplace le rôle par Parent, sans pouvoir refaire la signature
        var vrai = JetonsDeTest.Creer(NouvelId(), "Enfant");
        var triche = JetonsDeTest.ModifierPayload(vrai, "\"Enfant\"", "\"Parent\"");
        Assert.NotEqual(vrai, triche);

        // Act : il tente une route Parent
        var reponse = await ClientAvecToken(triche).GetAsync("/realisation/en-attente");

        // Assert : la signature ne correspond plus au contenu → token rejeté
        AssertRefus(reponse, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Z04_TokenSigneAvecUneAutreCle_Renvoie401()
    {
        var token = JetonsDeTest.Creer(NouvelId(), "Enfant", cle: "une-autre-cle-de-32-octets-au-moins-0123456789");
        AssertRefus(await ClientAvecToken(token).GetAsync("/tache"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Z05_TokenExpire_Renvoie401()
    {
        // Expiré depuis une minute : aucune tolérance d'horloge (ClockSkew = 0)
        var token = JetonsDeTest.Creer(NouvelId(), "Enfant", expiration: DateTime.UtcNow.AddMinutes(-1));
        AssertRefus(await ClientAvecToken(token).GetAsync("/tache"), HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("autre-api", FabriqueApi.JwtAudience)]     // émis par quelqu'un d'autre
    [InlineData(FabriqueApi.JwtEmetteur, "autre-app")]     // destiné à une autre application
    public async Task Z06_MauvaisEmetteurOuAudience_Renvoie401(string emetteur, string audience)
    {
        var token = JetonsDeTest.Creer(NouvelId(), "Enfant", emetteur: emetteur, audience: audience);
        AssertRefus(await ClientAvecToken(token).GetAsync("/tache"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Z07_TokenNonSigne_AlgNone_Renvoie401()
    {
        // Attaque classique : un token « alg: none », sans signature, que certaines bibliothèques acceptaient
        var token = JetonsDeTest.Creer(NouvelId(), "Parent", signe: false);
        AssertRefus(await ClientAvecToken(token).GetAsync("/realisation/en-attente"), HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Bearer pas-un-jwt")]
    [InlineData("Basic YXJ5YTpjaGF0MTIz")]   // autre schéma d'authentification (pseudo:mdp en base64)
    public async Task Z08_EnTeteMalForme_Renvoie401(string entete)
    {
        var requete = new HttpRequestMessage(HttpMethod.Get, "/tache");
        requete.Headers.TryAddWithoutValidation("Authorization", entete);
        AssertRefus(await Client.SendAsync(requete), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Z09_Refus_NeModifieRienEnBase()
    {
        // Arrange : une tâche de A avec une réalisation en attente, et A à 0 point
        var a = await InsererEnfant("Arya");
        var realisation = Realisation(a.Id, StatutRealisation.DeclareeFaite);
        var tache = await InsererTache(TypeTache.Individuelle, a.Id, executionMax: 3, executionFaite: 1, valeurBase: 10, realisations: realisation);

        // Act : sans token, A tente de déclarer ; avec son token Enfant, A tente de valider sa propre réalisation
        var sansToken = await Client.PostAsync($"/tache/{tache.Id}/declarer", null);
        var mauvaisRole = await ClientEnfant(a.Id).PostAsync($"/realisation/{realisation.Id}/valider", null);

        // Assert : 401 puis 403, et ni la tâche ni le solde n'ont bougé
        AssertRefus(sansToken, HttpStatusCode.Unauthorized);
        AssertRefus(mauvaisRole, HttpStatusCode.Forbidden);
        await AssertTacheInchangee(tache);
        Assert.Equal(0, (await RelireEnfant(a.Id)).Solde);
        Assert.Equal(StatutRealisation.DeclareeFaite, (await RelireTache(tache.Id)).Realisations.Single().Statut);
    }

    [Fact]
    public async Task Z10_SanteEtLogin_RestentAccessiblesSansToken()
    {
        // /health : le healthcheck Docker n'a pas de token ; /auth/login : c'est lui qui le fournit
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/health")).StatusCode);
        await InsererUtilisateur(Role.Enfant, "arya", "chat123");
        var login = await Client.PostAsJsonAsync("/auth/login", new { pseudo = "arya", mdp = "chat123" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }
}
