using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration des routes de RecompensesController (US2, côté enfant).
/// Les identifiants L-xx (lister) et A-xx (acheter) renvoient aux scénarios de la page Confluence « 8 - Tests ».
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

    [Fact]
    public async Task L05_Lister_SansToken_Renvoie401()
    {
        // Act : client anonyme (avant l'authentification : en-tête X-Enfant-Id absent → 400)
        var reponse = await Client.GetAsync("/recompense");

        // Assert : 401, au format ProblemDetails (convention de la page 5)
        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
    }

    // ===== POST /recompense/{id}/acheter =====
    // Arrange commun : Léa (solde 100) et « Soirée cinéma » (Commune, prix 40, stock 2, Disponible).
    private async Task<(Enfant Lea, Recompense Cinema)> PreparerAchat(int solde = 100, int stock = 2,
        StatutRecompense statut = StatutRecompense.Disponible, params Achat[] achats)
    {
        var lea = await InsererEnfant("Léa", solde);
        var cinema = await InsererRecompenseCommune("Soirée cinéma", prixActuel: 40, stock: stock, statut: statut, achats);
        return (lea, cinema);
    }

    private const string MessageDejaEnCoursCommune =
        "Cette récompense est déjà en cours d'achat par un autre enfant, réessayez plus tard.";

    [Fact]
    public async Task A01_Acheter_Commune_DebiteReserveEtCreeLAchat()
    {
        // Arrange
        var (lea, cinema) = await PreparerAchat();

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert réponse : 200 { id, statut, prixPaye, soldeEnfant, stockRestant }, rien de plus
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(new[] { "id", "prixPaye", "soldeEnfant", "statut", "stockRestant" },
            corps.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal("EnAttenteDeValidation", corps.GetProperty("statut").GetString());
        Assert.Equal(40, corps.GetProperty("prixPaye").GetInt32());
        Assert.Equal(60, corps.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(1, corps.GetProperty("stockRestant").GetInt32());

        // Assert base (2 documents) : solde débité ; stock -1, récompense verrouillée,
        // un achat de Léa en attente, au prix figé
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(1, apres.Stock);
        Assert.Equal(StatutRecompense.Verrouillee, apres.Statut);
        Assert.Equal(40, apres.PrixActuel);   // le prix ne change qu'à la validation du parent
        var achat = Assert.Single(apres.Achats);
        Assert.Equal(corps.GetProperty("id").GetString(), achat.Id);
        Assert.Equal(lea.Id, achat.EnfantId);
        Assert.Equal(40, achat.PrixPaye);
        Assert.Equal(StatutAchat.EnAttenteDeValidation, achat.Statut);
    }

    [Fact]
    public async Task A02_Acheter_Individuelle_NeToucheQueLEtatDeLEnfant()
    {
        // Arrange : « 30 min de tablette », 30 points et stock 2 pour Léa, 50 points et stock 3 pour Tom
        var lea = await InsererEnfant("Léa", solde: 100);
        var tom = await InsererEnfant("Tom", solde: 100);
        var tablette = await InsererRecompenseIndividuelle("30 min de tablette",
            EtatPour(lea.Id, prixActuel: 30, stock: 2), EtatPour(tom.Id, prixActuel: 50, stock: 3));

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{tablette.Id}/acheter", null);

        // Assert réponse : Léa paie SON prix
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(30, corps.GetProperty("prixPaye").GetInt32());
        Assert.Equal(70, corps.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(1, corps.GetProperty("stockRestant").GetInt32());

        // Assert base : seule l'entrée de Léa change ; Tom et son solde sont intacts
        var apres = await RelireRecompense(tablette.Id);
        var etatLea = apres.ParEnfant!.Single(e => e.EnfantId == lea.Id);
        Assert.Equal(1, etatLea.Stock);
        Assert.Equal(StatutRecompense.Verrouillee, etatLea.Statut);
        var etatTom = apres.ParEnfant!.Single(e => e.EnfantId == tom.Id);
        Assert.Equal(3, etatTom.Stock);
        Assert.Equal(StatutRecompense.Disponible, etatTom.Statut);
        Assert.Equal(lea.Id, Assert.Single(apres.Achats).EnfantId);
        Assert.Equal(70, (await RelireEnfant(lea.Id)).Solde);
        Assert.Equal(100, (await RelireEnfant(tom.Id)).Solde);
    }

    [Fact]
    public async Task A03_Acheter_SoldeEgalAuPrix_EstAccepte()
    {
        // Arrange : solde exactement égal au prix (critère « supérieur ou égal », page 3)
        var (lea, cinema) = await PreparerAchat(solde: 40);

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(0, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task A04_Acheter_RecompenseInexistante_Renvoie404()
    {
        // Arrange : Léa existe, la récompense non
        var lea = await InsererEnfant("Léa", solde: 100);

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{NouvelId()}/acheter", null);

        // Assert : 404, solde intact
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Récompense introuvable");
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task A05_Acheter_IndividuelleSansEntreePourLEnfant_Renvoie404()
    {
        // Arrange : « Bonbons », réservée à Tom
        var lea = await InsererEnfant("Léa", solde: 100);
        var bonbons = await InsererRecompenseIndividuelle("Bonbons", EtatPour(NouvelId(), prixActuel: 10));

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{bonbons.Id}/acheter", null);

        // Assert : invisible pour Léa, donc introuvable ; rien de modifié
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Récompense introuvable");
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(bonbons);
    }

    [Fact]
    public async Task A06_Acheter_RecompenseDesactivee_Renvoie422Indisponible()
    {
        // Arrange : récompense mise hors saison par le parent (stock et solde suffisants)
        var (lea, cinema) = await PreparerAchat(statut: StatutRecompense.Desactivee);

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert : 422, rien de modifié (pas de débit)
        await AssertErreur(reponse, (HttpStatusCode)422, "Récompense indisponible");
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(cinema);
    }

    [Fact]
    public async Task A07_Acheter_SoldeInsuffisant_Renvoie422SansRienModifier()
    {
        // Arrange : 39 points pour un prix de 40
        var (lea, cinema) = await PreparerAchat(solde: 39);

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert
        await AssertErreur(reponse, (HttpStatusCode)422, "Solde insuffisant pour cet achat.");
        Assert.Equal(39, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(cinema);
    }

    [Fact]
    public async Task A08_Acheter_StockEpuise_Renvoie422EtRembourse()
    {
        // Arrange : récompense disponible mais stock à 0
        var (lea, cinema) = await PreparerAchat(stock: 0);

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert : 422 ; état final identique à l'état initial (solde débité puis remboursé), aucun achat
        await AssertErreur(reponse, (HttpStatusCode)422, "Cette récompense est en rupture de stock pour la période actuelle.");
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(cinema);
    }

    [Fact]
    public async Task A09_Acheter_CommuneEnCoursDAchatParUnAutreEnfant_Renvoie409EtRembourse()
    {
        // Arrange : Tom a acheté la Soirée cinéma, en attente de validation (récompense verrouillée)
        var achatTom = Achat(NouvelId(), prixPaye: 40);
        var (lea, cinema) = await PreparerAchat(100, 1, StatutRecompense.Verrouillee, achatTom);

        // Act : Léa tente de l'acheter à son tour
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert : 409 ; solde de Léa inchangé (remboursé), stock et achat de Tom intacts
        await AssertErreur(reponse, HttpStatusCode.Conflict, MessageDejaEnCoursCommune);
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(cinema);
        Assert.Equal(achatTom.Id, Assert.Single((await RelireRecompense(cinema.Id)).Achats).Id);
    }

    [Fact]
    public async Task A10_Acheter_IndividuelleAvecSonAchatEnAttente_Renvoie409()
    {
        // Arrange : Léa a déjà acheté sa tablette, en attente de validation (son entrée est verrouillée)
        var lea = await InsererEnfant("Léa", solde: 100);
        var tablette = await InsererRecompenseIndividuelle("30 min de tablette",
            EtatPour(lea.Id, prixActuel: 30, stock: 1, statut: StatutRecompense.Verrouillee));
        await Contexte.Recompenses.UpdateOneAsync(r => r.Id == tablette.Id,
            Builders<Recompense>.Update.Push(r => r.Achats, Achat(lea.Id, prixPaye: 30)));
        tablette = await RelireRecompense(tablette.Id);

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{tablette.Id}/acheter", null);

        // Assert : 409 avec un message propre à l'Individuelle ; solde inchangé (remboursé), rien de modifié
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Un achat de cette récompense est déjà en attente de validation.");
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(tablette);
    }

    [Fact]
    public async Task A11_Acheter_IdentifiantDeRecompenseInvalide_Renvoie400()
    {
        // Arrange
        var (lea, cinema) = await PreparerAchat();

        // Act : enfant connecté, mais id de récompense qui n'est pas un ObjectId
        var reponse = await ClientEnfant(lea.Id).PostAsync("/recompense/abc/acheter", null);

        // Assert : 400 ProblemDetails, rien de modifié
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(cinema);
    }

    [Fact]
    public async Task A12_Acheter_SansToken_Renvoie401EtRienNeChange()
    {
        // Arrange
        var (lea, cinema) = await PreparerAchat();

        // Act : client anonyme (avant l'authentification : cas « en-tête absent » d'A-11, en 400)
        var reponse = await Client.PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert : 401 ProblemDetails, solde et récompense inchangés
        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(cinema);
    }

    private static async Task<List<JsonElement>> LireListe(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var liste = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(liste);
        return liste;
    }
}
