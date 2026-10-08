using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration des routes de RecompensesController (US2, côté enfant).
/// Les identifiants L-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class RecompensesTests : TestIntegration
{
    public RecompensesTests(FabriqueApi fabrique) : base(fabrique) { }

    // ===== GET /recompense =====

    [Fact]
    public async Task L01_Lister_AucuneRecompense_RenvoieListeVide()
    {
        // Arrange : base vide (nettoyage automatique), un enfant quelconque
        var client = ClientEnfant(NouvelId());

        // Act
        var reponse = await client.GetAsync("/recompense");

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var recompenses = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(recompenses);
        Assert.Empty(recompenses);
    }

    [Fact]
    public async Task L02_Lister_RenvoieLesCommunesEtSesIndividuelles_JamaisCellesDUnAutreEnfant()
    {
        // Arrange : une Commune, une Individuelle avec une entrée pour A (et B),
        // une Individuelle réservée à B, une Commune désactivée (listée quand même : l'appli grise)
        var enfantA = NouvelId();
        var enfantB = NouvelId();
        await InsererRecompenseCommune("Soirée cinéma");
        await InsererRecompenseIndividuelle("30 min de tablette", EtatPour(enfantA), EtatPour(enfantB));
        await InsererRecompenseIndividuelle("Bonbons", EtatPour(enfantB));
        await InsererRecompenseCommune("Sortie piscine", statut: StatutRecompense.Desactivee);

        // Act : A demande sa liste
        var reponse = await ClientEnfant(enfantA).GetAsync("/recompense");

        // Assert réponse : les 3 récompenses visibles par A, jamais « Bonbons » (ordre non garanti, donc trié)
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var recompenses = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(recompenses);
        var titres = recompenses.Select(r => r.GetProperty("titre").GetString()).OrderBy(t => t);
        Assert.Equal(new[] { "30 min de tablette", "Soirée cinéma", "Sortie piscine" }, titres);

        // Assert base : une lecture ne modifie rien
        Assert.Equal(4, await Contexte.Recompenses.CountDocumentsAsync(FilterDefinition<Recompense>.Empty));
    }

    [Fact]
    public async Task L03_Lister_RenvoieLeFormatDuContrat_ChampsExactsEtEnumsEnTexte()
    {
        // Arrange : une Commune verrouillée, avec un historique de 2 achats
        var enfantA = NouvelId();
        await InsererRecompenseCommune("Soirée cinéma", prixActuel: 40, stock: 3, statut: StatutRecompense.Verrouillee,
            new Achat { Id = NouvelId(), EnfantId = enfantA, DateAchat = DateTime.UtcNow, PrixPaye = 35, Statut = StatutAchat.Validee },
            new Achat { Id = NouvelId(), EnfantId = enfantA, DateAchat = DateTime.UtcNow, PrixPaye = 40, Statut = StatutAchat.EnAttenteDeValidation });

        // Act
        var reponse = await ClientEnfant(enfantA).GetAsync("/recompense");

        // Assert : exactement les 6 champs du contrat (page 5), sans l'historique des achats
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var recompenses = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(recompenses);
        var recompense = recompenses.Single();
        Assert.Equal(
            new[] { "id", "prixActuel", "statut", "stock", "titre", "typeRecompense" },
            recompense.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(40, recompense.GetProperty("prixActuel").GetInt32());
        Assert.Equal(3, recompense.GetProperty("stock").GetInt32());

        // Valeurs d'enum en texte, identiques à la page 6 (jamais un nombre)
        Assert.Equal("Verrouillee", recompense.GetProperty("statut").GetString());
        Assert.Equal("Commune", recompense.GetProperty("typeRecompense").GetString());
    }

    [Fact]
    public async Task L04_Lister_Individuelle_RenvoieLePrixLeStockEtLeStatutDeLEnfantAppelant()
    {
        // Arrange : même récompense Individuelle, état différent pour A et pour B
        var enfantA = NouvelId();
        var enfantB = NouvelId();
        await InsererRecompenseIndividuelle("30 min de tablette",
            EtatPour(enfantA, prixActuel: 30, stock: 2),
            EtatPour(enfantB, prixActuel: 50, stock: 0, statut: StatutRecompense.Verrouillee));

        // Act : chaque enfant demande sa liste
        var vueA = (await LireListe(await ClientEnfant(enfantA).GetAsync("/recompense"))).Single();
        var vueB = (await LireListe(await ClientEnfant(enfantB).GetAsync("/recompense"))).Single();

        // Assert : chacun voit uniquement son propre état
        Assert.Equal(30, vueA.GetProperty("prixActuel").GetInt32());
        Assert.Equal(2, vueA.GetProperty("stock").GetInt32());
        Assert.Equal("Disponible", vueA.GetProperty("statut").GetString());

        Assert.Equal(50, vueB.GetProperty("prixActuel").GetInt32());
        Assert.Equal(0, vueB.GetProperty("stock").GetInt32());
        Assert.Equal("Verrouillee", vueB.GetProperty("statut").GetString());
    }

    [Theory]
    [InlineData(null)]     // aucun en-tête X-Enfant-Id
    [InlineData("abc")]    // en-tête présent, mais pas un identifiant valide
    public async Task L05_Lister_SansIdentiteValide_Renvoie400(string? enfantId)
    {
        // Arrange : un client sans en-tête, ou avec un id invalide
        var client = enfantId is null ? Client : ClientEnfant(enfantId);

        // Act
        var reponse = await client.GetAsync("/recompense");

        // Assert : 400, au format ProblemDetails (convention de la page 5)
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
    }

    private static async Task<List<JsonElement>> LireListe(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var liste = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(liste);
        return liste;
    }
}
