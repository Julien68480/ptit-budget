using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;

namespace Api.IntegrationTests;

/// <summary>
/// Tests de la clé d'idempotence de POST /tache/{id}/declarer (décision du 26/10/2026).
/// L'application mobile met en file les déclarations faites hors ligne, avec une clé unique
/// par déclaration (en-tête Idempotency-Key), et les renvoie au retour du réseau. Si une réponse
/// se perd, la même déclaration peut arriver plusieurs fois : elle ne doit compter qu'une fois.
/// Les identifiants I-xx renvoient aux scénarios de la page Confluence « 8.1 ».
/// </summary>
public class IdempotenceTests : TestIntegration
{
    private const string EnTete = "Idempotency-Key";

    public IdempotenceTests(FabriqueApi fabrique) : base(fabrique) { }

    // Déclaration avec une clé d'idempotence (Act commun).
    private static Task<HttpResponseMessage> Declarer(HttpClient client, string tacheId, string cle)
    {
        var requete = new HttpRequestMessage(HttpMethod.Post, $"/tache/{tacheId}/declarer");
        requete.Headers.Add(EnTete, cle);
        return client.SendAsync(requete);
    }

    private static async Task<string?> IdRealisation(HttpResponseMessage reponse)
        => (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

    private static string NouvelleCle() => Guid.NewGuid().ToString();

    [Fact]
    public async Task I01_Declarer_AvecCle_EnregistreLaCleDansLaRealisation()
    {
        // Arrange
        var lea = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, lea, executionMax: 2);
        var cle = NouvelleCle();

        // Act
        var reponse = await Declarer(ClientEnfant(lea), tache.Id, cle);

        // Assert : déclaration normale (200, compteur 1/2), la clé est gardée avec la réalisation
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(1, enBase.ExecutionFaite);
        Assert.Equal(cle, Assert.Single(enBase.Realisations).CleIdempotence);
    }

    [Fact]
    public async Task I02_Declarer_MemeCleDeuxFois_NeCompteQuUneFois()
    {
        // Arrange : limite 2, pour que la 2e déclaration soit possible si elle était comptée
        var lea = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, lea, executionMax: 2);
        var cle = NouvelleCle();
        var client = ClientEnfant(lea);

        // Act : la même déclaration renvoyée (réponse perdue la première fois)
        var premiere = await Declarer(client, tache.Id, cle);
        var seconde = await Declarer(client, tache.Id, cle);

        // Assert : 2 × 200 avec la MÊME réalisation ; compteur 1/2, une seule réalisation
        Assert.Equal(HttpStatusCode.OK, premiere.StatusCode);
        Assert.Equal(HttpStatusCode.OK, seconde.StatusCode);
        Assert.Equal(await IdRealisation(premiere), await IdRealisation(seconde));
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(1, enBase.ExecutionFaite);
        Assert.Single(enBase.Realisations);
        Assert.Equal(StatutTache.Disponible, enBase.Statut);
    }

    [Fact]
    public async Task I03_Declarer_MemeCleApresVerrouillage_Renvoie200SansRienModifier()
    {
        // Arrange : limite 1, la première déclaration verrouille la tâche
        var lea = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, lea, executionMax: 1);
        var cle = NouvelleCle();
        var client = ClientEnfant(lea);
        var premiere = await Declarer(client, tache.Id, cle);

        // Act : renvoi de la même déclaration, alors que la tâche est maintenant Verrouillee
        var seconde = await Declarer(client, tache.Id, cle);

        // Assert : 200 et non 422 « Limite déjà atteinte » : c'est la même déclaration, déjà prise en compte
        Assert.Equal(HttpStatusCode.OK, seconde.StatusCode);
        Assert.Equal(await IdRealisation(premiere), await IdRealisation(seconde));
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(1, enBase.ExecutionFaite);
        Assert.Single(enBase.Realisations);
        Assert.Equal(StatutTache.Verrouillee, enBase.Statut);
    }

    [Fact]
    public async Task I04_Declarer_MemeCleApresValidation_RenvoieLaRealisationValidee()
    {
        // Arrange : la déclaration a été envoyée, puis validée par le parent
        var lea = await InsererEnfant("Léa", solde: 100);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, executionMax: 2, valeurBase: 10);
        var cle = NouvelleCle();
        var client = ClientEnfant(lea.Id);
        var idPremiere = await IdRealisation(await Declarer(client, tache.Id, cle));
        await ClientParent.PostAsync($"/realisation/{idPremiere}/valider", null);

        // Act : le téléphone, qui n'avait pas reçu la réponse, renvoie la déclaration
        var seconde = await Declarer(client, tache.Id, cle);

        // Assert : 200, la réalisation existante (Validee) ; rien n'est recompté ni recrédité
        Assert.Equal(HttpStatusCode.OK, seconde.StatusCode);
        var corps = await seconde.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(idPremiere, corps.GetProperty("id").GetString());
        Assert.Equal("Validee", corps.GetProperty("statut").GetString());
        Assert.Equal(1, (await RelireTache(tache.Id)).ExecutionFaite);
        Assert.Equal(110, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task I05_Declarer_DeuxClesDifferentes_CreeDeuxRealisations()
    {
        // Arrange : limite 2 ; l'enfant a vraiment fait la tâche deux fois
        var lea = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, lea, executionMax: 2);
        var client = ClientEnfant(lea);

        // Act
        var premiere = await Declarer(client, tache.Id, NouvelleCle());
        var seconde = await Declarer(client, tache.Id, NouvelleCle());

        // Assert : deux déclarations distinctes, la tâche atteint sa limite
        Assert.NotEqual(await IdRealisation(premiere), await IdRealisation(seconde));
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(2, enBase.ExecutionFaite);
        Assert.Equal(2, enBase.Realisations.Count);
        Assert.Equal(StatutTache.Verrouillee, enBase.Statut);
    }

    [Fact]
    public async Task I06_Declarer_MemeCleParUnAutreEnfant_NeLesConfondPas()
    {
        // Arrange : tâche Commune limitée à 2, deux enfants (cas improbable : une clé est aléatoire)
        var lea = NouvelId();
        var tom = NouvelId();
        var tache = await InsererTache(TypeTache.Commune, enfantId: null, executionMax: 2);
        var cle = NouvelleCle();

        // Act
        var deLea = await Declarer(ClientEnfant(lea), tache.Id, cle);
        var deTom = await Declarer(ClientEnfant(tom), tache.Id, cle);

        // Assert : chaque enfant a sa propre réalisation, jamais celle de l'autre
        Assert.Equal(HttpStatusCode.OK, deTom.StatusCode);
        Assert.NotEqual(await IdRealisation(deLea), await IdRealisation(deTom));
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(2, enBase.ExecutionFaite);
        Assert.Equal(new[] { lea, tom }.OrderBy(i => i), enBase.Realisations.Select(r => r.EnfantId).OrderBy(i => i));
    }

    [Theory]
    [InlineData("abc")]                                     // trop courte (8 caractères minimum)
    [InlineData("cle avec des espaces")]                    // caractères interdits
    [InlineData("<script>alert(1)</script>")]               // caractères interdits
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789")]  // 70 > 64 caractères
    public async Task I07_Declarer_CleInvalide_Renvoie400SansRienModifier(string cle)
    {
        // Arrange
        var lea = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, lea, executionMax: 2);

        // Act
        var reponse = await Declarer(ClientEnfant(lea), tache.Id, cle);

        // Assert : refusée avant tout accès à la base
        await AssertErreur(reponse, HttpStatusCode.BadRequest, "Clé d'idempotence invalide.");
        await AssertTacheInchangee(tache);
    }

    [Fact]
    public async Task I08_Declarer_MemeCle10FoisEnMemeTemps_UneSeuleRealisation()
    {
        // Arrange : limite 5 ; 10 renvois simultanés de la même déclaration
        var lea = NouvelId();
        var tache = await InsererTache(TypeTache.Individuelle, lea, executionMax: 5);
        var cle = NouvelleCle();
        var client = ClientEnfant(lea);

        // Act
        var reponses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Declarer(client, tache.Id, cle)));

        // Assert : 10 × 200, tous avec la même réalisation ; compteur 1, une seule réalisation
        Assert.All(reponses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var ids = await Task.WhenAll(reponses.Select(IdRealisation));
        Assert.Single(ids.Distinct());
        var enBase = await RelireTache(tache.Id);
        Assert.Equal(1, enBase.ExecutionFaite);
        Assert.Single(enBase.Realisations);
    }
}
