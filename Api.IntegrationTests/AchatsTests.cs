using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration des routes de AchatsController (US2, côté parent).
/// Les identifiants E-xx (en attente), VA-xx (valider) et RA-xx (refuser) renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class AchatsTests : TestIntegration
{
    public AchatsTests(FabriqueApi fabrique) : base(fabrique) { }

    // ===== GET /achat/en-attente =====

    [Fact]
    public async Task E01_ListerEnAttente_AucunAchat_RenvoieListeVide()
    {
        // Arrange : une récompense sans aucun achat
        await InsererRecompenseCommune("Soirée cinéma");

        // Act (route Parent : pas d'identité avant l'authentification)
        var reponse = await ClientParent.GetAsync("/achat/en-attente");

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var achats = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(achats);
        Assert.Empty(achats);
    }

    [Fact]
    public async Task E02_ListerEnAttente_RenvoieUniquementLesAchatsEnAttente_DesDeuxTypesDeRecompense()
    {
        // Arrange : 2 enfants, une Commune et une Individuelle, 5 achats dont 3 en attente (2 sur la même récompense)
        var lea = await InsererEnfant("Léa");
        var tom = await InsererEnfant("Tom");
        var attenteLea = Achat(lea.Id, prixPaye: 40);
        var attenteTom1 = Achat(tom.Id, prixPaye: 30);
        var attenteTom2 = Achat(tom.Id, prixPaye: 35);
        await InsererRecompenseCommune("Soirée cinéma", achats: new[]
        {
            attenteLea, Achat(tom.Id, prixPaye: 40, StatutAchat.Validee),
        });
        var tablette = await InsererRecompenseIndividuelle("30 min de tablette", EtatPour(lea.Id), EtatPour(tom.Id));
        await Contexte.Recompenses.UpdateOneAsync(r => r.Id == tablette.Id,
            Builders<Recompense>.Update.PushEach(r => r.Achats,
                new[] { attenteTom1, Achat(lea.Id, prixPaye: 30, StatutAchat.Refusee), attenteTom2 }));

        // Act
        var reponse = await ClientParent.GetAsync("/achat/en-attente");

        // Assert : exactement les 3 achats EnAttenteDeValidation, jamais les Validee ni les Refusee
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var achats = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(achats);
        var ids = achats.Select(a => a.GetProperty("id").GetString()).OrderBy(id => id);
        Assert.Equal(new[] { attenteLea.Id, attenteTom1.Id, attenteTom2.Id }.OrderBy(id => id), ids);
    }

    [Fact]
    public async Task E03_ListerEnAttente_RenvoieLeFormatDuContrat()
    {
        // Arrange : un achat en attente de Léa sur « Soirée cinéma », payé 40
        var lea = await InsererEnfant("Léa");
        var attente = Achat(lea.Id, prixPaye: 40);
        await InsererRecompenseCommune("Soirée cinéma", prixActuel: 45, achats: attente);

        // Act
        var reponse = await ClientParent.GetAsync("/achat/en-attente");

        // Assert : { id, titre, enfant: { id, prenom }, prixPaye, dateAchat }, rien de plus
        var achats = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(achats);
        var a = achats.Single();
        Assert.Equal(new[] { "dateAchat", "enfant", "id", "prixPaye", "titre" },
            a.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(attente.Id, a.GetProperty("id").GetString());              // l'id à envoyer à valider / refuser
        Assert.Equal("Soirée cinéma", a.GetProperty("titre").GetString());      // titre de la récompense
        Assert.Equal(40, a.GetProperty("prixPaye").GetInt32());                 // prix figé, pas le prix actuel (45)
        var enfant = a.GetProperty("enfant");
        Assert.Equal(new[] { "id", "prenom" }, enfant.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(lea.Id, enfant.GetProperty("id").GetString());
        Assert.Equal("Léa", enfant.GetProperty("prenom").GetString());
        Assert.True(a.GetProperty("dateAchat").TryGetDateTime(out _));
    }

    [Fact]
    public async Task E04_ListerEnAttente_TrieDuPlusAncienAuPlusRecent()
    {
        // Arrange : 3 achats en attente, insérés dans le désordre, sur 2 récompenses
        var lea = await InsererEnfant("Léa");
        var maintenant = DateTime.UtcNow;
        var ilYa1Jour = Achat(lea.Id, prixPaye: 10);
        ilYa1Jour.DateAchat = maintenant.AddDays(-1);
        var ilYa3Jours = Achat(lea.Id, prixPaye: 10);
        ilYa3Jours.DateAchat = maintenant.AddDays(-3);
        var ilYa2Jours = Achat(lea.Id, prixPaye: 10);
        ilYa2Jours.DateAchat = maintenant.AddDays(-2);
        await InsererRecompenseCommune("Soirée cinéma", achats: new[] { ilYa1Jour, ilYa3Jours });
        await InsererRecompenseCommune("Sortie piscine", achats: ilYa2Jours);

        // Act
        var reponse = await ClientParent.GetAsync("/achat/en-attente");

        // Assert : le plus ancien en premier, quel que soit l'ordre en base
        var achats = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(achats);
        Assert.Equal(new[] { ilYa3Jours.Id, ilYa2Jours.Id, ilYa1Jour.Id },
            achats.Select(a => a.GetProperty("id").GetString()));
    }

    // ===== POST /achat/{id}/valider =====
    // Arrange commun (valider et refuser) : Léa (solde 60) a acheté « Soirée cinéma » (Commune, prix 40, hausse 5, max 60,
    // stock 1, verrouillée par son achat) ; l'achat payé 40 est en attente de validation.
    private async Task<(Enfant Lea, Recompense Cinema, Achat Attente)> PreparerAchatEnAttente(
        int prixActuel = 40, StatutAchat statutAchat = StatutAchat.EnAttenteDeValidation)
    {
        var lea = await InsererEnfant("Léa", solde: 60);
        var attente = Achat(lea.Id, prixPaye: 40, statutAchat);
        var cinema = new Recompense
        {
            Titre = "Soirée cinéma", TypeRecompense = TypeRecompense.Commune,
            PrixMin = 30, PrixMax = 60, TauxAugmentation = 5,
            PrixActuel = prixActuel, Stock = 1, Statut = StatutRecompense.Verrouillee,
            Achats = new List<Achat> { attente },
        };
        await Contexte.Recompenses.InsertOneAsync(cinema);
        return (lea, cinema, attente);
    }

    [Fact]
    public async Task VA01_Valider_Commune_AugmenteLePrixEtDeverrouille_SansToucherSoldeNiStock()
    {
        // Arrange
        var (lea, cinema, attente) = await PreparerAchatEnAttente();

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/valider", null);

        // Assert réponse : 200 { id, statut: Validee, nouveauPrix }, rien de plus
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(new[] { "id", "nouveauPrix", "statut" },
            corps.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(attente.Id, corps.GetProperty("id").GetString());
        Assert.Equal("Validee", corps.GetProperty("statut").GetString());
        Assert.Equal(45, corps.GetProperty("nouveauPrix").GetInt32());   // 40 + 5

        // Assert base : achat validé, prix augmenté, récompense déverrouillée ;
        // stock et solde inchangés (déjà mis à jour lors de l'achat, page 3)
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(StatutAchat.Validee, Assert.Single(apres.Achats).Statut);
        Assert.Equal(45, apres.PrixActuel);
        Assert.Equal(StatutRecompense.Disponible, apres.Statut);
        Assert.Equal(1, apres.Stock);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);

        // L'achat disparaît de la liste d'attente du parent (page 3)
        var enAttente = await ClientParent.GetFromJsonAsync<List<JsonElement>>("/achat/en-attente");
        Assert.NotNull(enAttente);
        Assert.Empty(enAttente);
    }

    [Fact]
    public async Task VA02_Valider_Individuelle_NeToucheQueLEtatDeLAcheteur()
    {
        // Arrange : « 30 min de tablette » (hausse 5, max 40) ; Léa l'a achetée à 30 (entrée verrouillée),
        // Tom a son propre état (50, disponible)
        var lea = await InsererEnfant("Léa", solde: 70);
        var tom = await InsererEnfant("Tom", solde: 100);
        var attente = Achat(lea.Id, prixPaye: 30);
        var tablette = new Recompense
        {
            Titre = "30 min de tablette", TypeRecompense = TypeRecompense.Individuelle,
            PrixMin = 10, PrixMax = 40, TauxAugmentation = 5,
            ParEnfant = new List<EtatRecompenseEnfant>
            {
                EtatPour(lea.Id, prixActuel: 30, stock: 1, statut: StatutRecompense.Verrouillee),
                EtatPour(tom.Id, prixActuel: 50, stock: 3),
            },
            Achats = new List<Achat> { attente },
        };
        await Contexte.Recompenses.InsertOneAsync(tablette);

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/valider", null);

        // Assert : le prix de Léa augmente et son entrée est déverrouillée ; Tom n'est pas touché
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(35, corps.GetProperty("nouveauPrix").GetInt32());
        var apres = await RelireRecompense(tablette.Id);
        var etatLea = apres.ParEnfant!.Single(e => e.EnfantId == lea.Id);
        Assert.Equal(35, etatLea.PrixActuel);
        Assert.Equal(StatutRecompense.Disponible, etatLea.Statut);
        Assert.Equal(1, etatLea.Stock);
        var etatTom = apres.ParEnfant!.Single(e => e.EnfantId == tom.Id);
        Assert.Equal(50, etatTom.PrixActuel);
        Assert.Equal(StatutRecompense.Disponible, etatTom.Statut);
        Assert.Equal(3, etatTom.Stock);
        Assert.Equal(StatutAchat.Validee, Assert.Single(apres.Achats).Statut);
    }

    [Theory]
    [InlineData(58)]   // 58 + 5 = 63 dépasserait le plafond : bloqué à 60
    [InlineData(60)]   // déjà au plafond : reste à 60
    public async Task VA03_Valider_AuPrixPlafond_NeDepassePasPrixMax(int prixActuel)
    {
        // Arrange (FR403-100) : prix max 60
        var (_, cinema, attente) = await PreparerAchatEnAttente(prixActuel);

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/valider", null);

        // Assert : 200, le prix ne dépasse jamais prix_max
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(60, (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nouveauPrix").GetInt32());
        Assert.Equal(60, (await RelireRecompense(cinema.Id)).PrixActuel);
    }

    [Fact]
    public async Task VA04_Valider_AchatInexistant_Renvoie404()
    {
        // Arrange : un achat existe, mais on en valide un autre (id inconnu)
        var (lea, cinema, _) = await PreparerAchatEnAttente();

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{NouvelId()}/valider", null);

        // Assert : 404, rien de modifié
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Achat introuvable");
        await AssertRecompenseInchangee(cinema);
        Assert.Equal(StatutAchat.EnAttenteDeValidation, Assert.Single((await RelireRecompense(cinema.Id)).Achats).Statut);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task VA05_Valider_DeuxFois_Renvoie409EtNAugmenteQuUneFois()
    {
        // Arrange : première validation réussie (prix 40 → 45)
        var (_, cinema, attente) = await PreparerAchatEnAttente();
        var premiere = await ClientParent.PostAsync($"/achat/{attente.Id}/valider", null);
        Assert.Equal(HttpStatusCode.OK, premiere.StatusCode);

        // Act : deuxième validation du même achat (double clic)
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/valider", null);

        // Assert : 409, le prix n'a été augmenté qu'une seule fois
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Achat déjà validé ou refusé");
        Assert.Equal(45, (await RelireRecompense(cinema.Id)).PrixActuel);
    }

    [Fact]
    public async Task VA06_Valider_AchatRefuse_Renvoie409()
    {
        // Arrange : l'achat a déjà été refusé par le parent
        var (_, cinema, attente) = await PreparerAchatEnAttente(statutAchat: StatutAchat.Refusee);

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/valider", null);

        // Assert : 409, prix et achat inchangés
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Achat déjà validé ou refusé");
        await AssertRecompenseInchangee(cinema);
        Assert.Equal(StatutAchat.Refusee, Assert.Single((await RelireRecompense(cinema.Id)).Achats).Statut);
    }

    [Fact]
    public async Task VA07_Valider_IdentifiantInvalide_Renvoie400()
    {
        // Arrange
        var (_, cinema, _) = await PreparerAchatEnAttente();

        // Act
        var reponse = await ClientParent.PostAsync("/achat/abc/valider", null);

        // Assert : 400 ProblemDetails, rien de modifié
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        await AssertRecompenseInchangee(cinema);
    }

    // ===== POST /achat/{id}/refuser =====

    [Fact]
    public async Task RA01_Refuser_Commune_RembourseLePrixPayeRestaureLeStockEtDeverrouille()
    {
        // Arrange : le prix actuel (45) a changé depuis l'achat (payé 40)
        var (lea, cinema, attente) = await PreparerAchatEnAttente(prixActuel: 45);

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);

        // Assert réponse : 200 { id, statut: Refusee, soldeEnfant, stockRestant }, rien de plus
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(new[] { "id", "soldeEnfant", "statut", "stockRestant" },
            corps.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(attente.Id, corps.GetProperty("id").GetString());
        Assert.Equal("Refusee", corps.GetProperty("statut").GetString());
        Assert.Equal(100, corps.GetProperty("soldeEnfant").GetInt32());   // 60 + 40 (le prix PAYÉ)
        Assert.Equal(2, corps.GetProperty("stockRestant").GetInt32());

        // Assert base (2 documents) : achat refusé, stock + 1, déverrouillée, prix inchangé ; solde remboursé
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(StatutAchat.Refusee, Assert.Single(apres.Achats).Statut);
        Assert.Equal(2, apres.Stock);
        Assert.Equal(StatutRecompense.Disponible, apres.Statut);
        Assert.Equal(45, apres.PrixActuel);   // pas de hausse en cas de refus (page 3)
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);

        // L'achat disparaît de la liste d'attente du parent
        var enAttente = await ClientParent.GetFromJsonAsync<List<JsonElement>>("/achat/en-attente");
        Assert.NotNull(enAttente);
        Assert.Empty(enAttente);
    }

    [Fact]
    public async Task RA02_Refuser_Individuelle_NeToucheQueLEtatEtLeSoldeDeLAcheteur()
    {
        // Arrange : Léa a acheté sa tablette à 30 (entrée verrouillée, stock 1) ; Tom a son propre état
        var lea = await InsererEnfant("Léa", solde: 70);
        var tom = await InsererEnfant("Tom", solde: 100);
        var attente = Achat(lea.Id, prixPaye: 30);
        var tablette = new Recompense
        {
            Titre = "30 min de tablette", TypeRecompense = TypeRecompense.Individuelle,
            PrixMin = 10, PrixMax = 40, TauxAugmentation = 5,
            ParEnfant = new List<EtatRecompenseEnfant>
            {
                EtatPour(lea.Id, prixActuel: 30, stock: 1, statut: StatutRecompense.Verrouillee),
                EtatPour(tom.Id, prixActuel: 50, stock: 3),
            },
            Achats = new List<Achat> { attente },
        };
        await Contexte.Recompenses.InsertOneAsync(tablette);

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);

        // Assert : Léa remboursée, son stock restauré et son entrée déverrouillée ; Tom intact
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(100, corps.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(2, corps.GetProperty("stockRestant").GetInt32());
        var apres = await RelireRecompense(tablette.Id);
        var etatLea = apres.ParEnfant!.Single(e => e.EnfantId == lea.Id);
        Assert.Equal(2, etatLea.Stock);
        Assert.Equal(StatutRecompense.Disponible, etatLea.Statut);
        Assert.Equal(30, etatLea.PrixActuel);
        var etatTom = apres.ParEnfant!.Single(e => e.EnfantId == tom.Id);
        Assert.Equal(3, etatTom.Stock);
        Assert.Equal(50, etatTom.PrixActuel);
        Assert.Equal(StatutRecompense.Disponible, etatTom.Statut);
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        Assert.Equal(100, (await RelireEnfant(tom.Id)).Solde);
    }

    [Fact]
    public async Task RA03_Refuser_AchatInexistant_Renvoie404()
    {
        // Arrange : un achat existe, mais on en refuse un autre (id inconnu)
        var (lea, cinema, _) = await PreparerAchatEnAttente();

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{NouvelId()}/refuser", null);

        // Assert : 404, rien de modifié
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Achat introuvable");
        await AssertRecompenseInchangee(cinema);
        Assert.Equal(StatutAchat.EnAttenteDeValidation, Assert.Single((await RelireRecompense(cinema.Id)).Achats).Statut);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task RA04_Refuser_DeuxFois_Renvoie409EtNeRembourseQuUneFois()
    {
        // Arrange : premier refus réussi (solde 60 → 100, stock 1 → 2)
        var (lea, cinema, attente) = await PreparerAchatEnAttente();
        var premier = await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);
        Assert.Equal(HttpStatusCode.OK, premier.StatusCode);

        // Act : deuxième refus du même achat (double clic)
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);

        // Assert : 409 ; remboursé une seule fois, stock restauré une seule fois
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Achat déjà validé ou refusé");
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        Assert.Equal(2, (await RelireRecompense(cinema.Id)).Stock);
    }

    [Fact]
    public async Task RA05_Refuser_AchatValide_Renvoie409()
    {
        // Arrange : l'achat a déjà été validé (délivré)
        var (lea, cinema, attente) = await PreparerAchatEnAttente(statutAchat: StatutAchat.Validee);

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);

        // Assert : 409, pas de remboursement, stock inchangé
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Achat déjà validé ou refusé");
        await AssertRecompenseInchangee(cinema);
        Assert.Equal(StatutAchat.Validee, Assert.Single((await RelireRecompense(cinema.Id)).Achats).Statut);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task RA06_Refuser_IdentifiantInvalide_Renvoie400()
    {
        // Arrange
        var (lea, cinema, _) = await PreparerAchatEnAttente();

        // Act
        var reponse = await ClientParent.PostAsync("/achat/abc/refuser", null);

        // Assert : 400 ProblemDetails, rien de modifié
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        await AssertRecompenseInchangee(cinema);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
    }
}
