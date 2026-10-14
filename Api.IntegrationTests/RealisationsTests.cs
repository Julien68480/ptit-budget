using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration des routes de RealisationsController (US1, côté parent).
/// Les identifiants R-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class RealisationsTests : TestIntegration
{
    public RealisationsTests(FabriqueApi fabrique) : base(fabrique) { }

    // ===== GET /realisation/en-attente =====

    [Fact]
    public async Task R01_ListerEnAttente_AucuneRealisation_RenvoieListeVide()
    {
        // Arrange : une tâche sans aucune réalisation
        await InsererTache(TypeTache.Commune, enfantId: null);

        // Act (route Parent : pas d'identité avant l'authentification)
        var reponse = await ClientParent.GetAsync("/realisation/en-attente");

        // Assert
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        Assert.Empty(realisations);
    }

    [Fact]
    public async Task R02_ListerEnAttente_RenvoieUniquementLesDeclareeFaite_DeTousLesEnfants()
    {
        // Arrange : 2 enfants, 2 tâches, 5 réalisations dont 3 en attente (2 sur la même tâche)
        var lea = await InsererEnfant("Léa");
        var tom = await InsererEnfant("Tom");
        var attenteLea = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var attenteTom1 = Realisation(tom.Id, StatutRealisation.DeclareeFaite);
        var attenteTom2 = Realisation(tom.Id, StatutRealisation.DeclareeFaite);
        await InsererTache(TypeTache.Individuelle, lea.Id, executionMax: 3, executionFaite: 2,
            realisations: new[] { attenteLea, Realisation(lea.Id, StatutRealisation.Validee) });
        await InsererTache(TypeTache.Commune, enfantId: null, executionMax: 3, executionFaite: 3,
            realisations: new[] { attenteTom1, Realisation(lea.Id, StatutRealisation.Refusee), attenteTom2 });

        // Act
        var reponse = await ClientParent.GetAsync("/realisation/en-attente");

        // Assert : exactement les 3 réalisations DeclareeFaite, jamais les Validee ni les Refusee
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        var ids = realisations.Select(r => r.GetProperty("id").GetString()).OrderBy(id => id);
        Assert.Equal(new[] { attenteLea.Id, attenteTom1.Id, attenteTom2.Id }.OrderBy(id => id), ids);
    }

    [Fact]
    public async Task R03_ListerEnAttente_RenvoieLeFormatDuContrat()
    {
        // Arrange : une réalisation en attente de Léa sur « Ranger sa chambre »
        var lea = await InsererEnfant("Léa");
        var attente = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        await InsererTache(TypeTache.Individuelle, lea.Id, titre: "Ranger sa chambre", realisations: attente);

        // Act
        var reponse = await ClientParent.GetAsync("/realisation/en-attente");

        // Assert : { id, titre, enfant: { id, prenom }, dateDeclaration }, rien de plus
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        var r = realisations.Single();
        Assert.Equal(new[] { "dateDeclaration", "enfant", "id", "titre" },
            r.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(attente.Id, r.GetProperty("id").GetString());          // l'id à envoyer à valider
        Assert.Equal("Ranger sa chambre", r.GetProperty("titre").GetString()); // titre de la tâche
        var enfant = r.GetProperty("enfant");
        Assert.Equal(new[] { "id", "prenom" }, enfant.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(lea.Id, enfant.GetProperty("id").GetString());
        Assert.Equal("Léa", enfant.GetProperty("prenom").GetString());
        Assert.True(r.GetProperty("dateDeclaration").TryGetDateTime(out _));
    }

    [Fact]
    public async Task R04_ListerEnAttente_TrieDeLaPlusAncienneALaPlusRecente()
    {
        // Arrange : 3 réalisations en attente, insérées dans le désordre, sur 2 tâches
        var lea = await InsererEnfant("Léa");
        var maintenant = DateTime.UtcNow;
        var ilYa1Jour = Realisation(lea.Id, StatutRealisation.DeclareeFaite, maintenant.AddDays(-1));
        var ilYa3Jours = Realisation(lea.Id, StatutRealisation.DeclareeFaite, maintenant.AddDays(-3));
        var ilYa2Jours = Realisation(lea.Id, StatutRealisation.DeclareeFaite, maintenant.AddDays(-2));
        await InsererTache(TypeTache.Individuelle, lea.Id, executionMax: 5, executionFaite: 2,
            realisations: new[] { ilYa1Jour, ilYa3Jours });
        await InsererTache(TypeTache.Commune, enfantId: null, executionMax: 5, executionFaite: 1,
            realisations: ilYa2Jours);

        // Act
        var reponse = await ClientParent.GetAsync("/realisation/en-attente");

        // Assert : la plus ancienne en premier, quel que soit l'ordre en base
        var realisations = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(realisations);
        Assert.Equal(new[] { ilYa3Jours.Id, ilYa2Jours.Id, ilYa1Jour.Id },
            realisations.Select(r => r.GetProperty("id").GetString()));
    }

    // ===== POST /realisation/{id}/valider =====

    // Arrange commun (valider et refuser) : Léa (solde 150), « Ranger sa chambre » (valeur 10,
    // limite 1/1 atteinte, donc Verrouillee) et une réalisation de Léa (en attente par défaut).
    private async Task<(Enfant Lea, Tache Tache, Realisation Attente)> PreparerValidation(
        StatutRealisation statutRealisation = StatutRealisation.DeclareeFaite)
    {
        var lea = await InsererEnfant("Léa", solde: 150);
        var attente = Realisation(lea.Id, statutRealisation);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, StatutTache.Verrouillee,
            executionMax: 1, executionFaite: 1, titre: "Ranger sa chambre", valeurBase: 10, realisations: attente);
        return (lea, tache, attente);
    }

    [Fact]
    public async Task V01_Valider_SansBonus_CrediteLaValeurDeBaseEtFigeLeGain()
    {
        // Arrange
        var (lea, tache, attente) = await PreparerValidation();

        // Act : sans body (bonus absent = 0)
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null);

        // Assert réponse : 200 { id, statut: Validee, soldeEnfant }
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(attente.Id, corps.GetProperty("id").GetString());
        Assert.Equal("Validee", corps.GetProperty("statut").GetString());
        Assert.Equal(160, corps.GetProperty("soldeEnfant").GetInt32());

        // Assert base (2 documents) : réalisation validée avec gain figé, solde crédité,
        // compteur et statut de la tâche inchangés (règle du 06/10)
        var tacheApres = await RelireTache(tache.Id);
        var realisation = Assert.Single(tacheApres.Realisations);
        Assert.Equal(StatutRealisation.Validee, realisation.Statut);
        Assert.Equal(10, realisation.GainTotal);
        Assert.Equal(1, tacheApres.ExecutionFaite);
        Assert.Equal(StatutTache.Verrouillee, tacheApres.Statut);
        Assert.Equal(160, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task V02_Valider_AvecBonus_CrediteValeurDeBasePlusBonus()
    {
        // Arrange
        var (lea, tache, attente) = await PreparerValidation();

        // Act : bonus de 20
        var reponse = await ClientParent.PostAsJsonAsync($"/realisation/{attente.Id}/valider", new { bonus = 20 });

        // Assert : 10 + 20 = 30 crédités et figés
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(180, corps.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(30, Assert.Single((await RelireTache(tache.Id)).Realisations).GainTotal);
        Assert.Equal(180, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task V03_Valider_BonusNegatif_Renvoie400SansRienModifier()
    {
        // Arrange
        var (lea, tache, attente) = await PreparerValidation();

        // Act
        var reponse = await ClientParent.PostAsJsonAsync($"/realisation/{attente.Id}/valider", new { bonus = -10 });

        // Assert : 400, réalisation toujours en attente, solde toujours 150
        await AssertErreur(reponse, HttpStatusCode.BadRequest, "Le bonus doit être un entier positif ou nul.");
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.DeclareeFaite, solde: 150);
    }

    [Fact]
    public async Task V04_Valider_RealisationInexistante_Renvoie404()
    {
        // Arrange : une réalisation existe, mais on en valide une autre (id inconnu)
        var (lea, tache, _) = await PreparerValidation();

        // Act
        var reponse = await ClientParent.PostAsync($"/realisation/{NouvelId()}/valider", null);

        // Assert
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Réalisation introuvable");
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.DeclareeFaite, solde: 150);
    }

    [Fact]
    public async Task V05_Valider_DeuxFois_Renvoie409EtNeCrediteQuUneFois()
    {
        // Arrange : première validation réussie (solde 150 → 160)
        var (lea, tache, attente) = await PreparerValidation();
        var premiere = await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null);
        Assert.Equal(HttpStatusCode.OK, premiere.StatusCode);

        // Act : deuxième validation de la même réalisation (double clic)
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null);

        // Assert : 409, et le solde n'a été crédité qu'une seule fois
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Réalisation déjà validée ou refusée");
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.Validee, solde: 160);
    }

    [Fact]
    public async Task V06_Valider_RealisationRefusee_Renvoie409()
    {
        // Arrange : la réalisation a déjà été refusée par le parent
        var (lea, tache, attente) = await PreparerValidation(StatutRealisation.Refusee);

        // Act
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null);

        // Assert : 409, pas de crédit
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Réalisation déjà validée ou refusée");
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.Refusee, solde: 150);
    }

    [Fact]
    public async Task V07_Valider_IdentifiantInvalide_Renvoie400()
    {
        // Arrange
        var (lea, tache, _) = await PreparerValidation();

        // Act
        var reponse = await ClientParent.PostAsync("/realisation/abc/valider", null);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.DeclareeFaite, solde: 150);
    }

    [Theory]
    [InlineData("{ \"bonus\": 2.5 }")]     // nombre à virgule
    [InlineData("{ \"bonus\": \"abc\" }")]  // pas un nombre
    public async Task V08_Valider_BonusNonEntier_Renvoie400SansRienModifier(string body)
    {
        // Arrange
        var (lea, tache, attente) = await PreparerValidation();

        // Act : body JSON écrit à la main (un objet C# ne pourrait pas contenir 2.5 dans un int)
        var contenu = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", contenu);

        // Assert : 400 ProblemDetails, réalisation toujours en attente, solde toujours 150
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.DeclareeFaite, solde: 150);
    }

    // ===== POST /realisation/{id}/refuser =====

    [Fact]
    public async Task F01_Refuser_DecrementeLeCompteurEtRendLaTacheDisponible()
    {
        // Arrange : tâche 1/1 Verrouillee, réalisation de Léa en attente, solde 150
        var (lea, tache, attente) = await PreparerValidation();

        // Act
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/refuser", null);

        // Assert réponse : 200 { id, statut: Refusee }
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(attente.Id, corps.GetProperty("id").GetString());
        Assert.Equal("Refusee", corps.GetProperty("statut").GetString());

        // Assert base : réalisation refusée, compteur 0/1, tâche redevenue Disponible, solde inchangé
        var tacheApres = await RelireTache(tache.Id);
        Assert.Equal(StatutRealisation.Refusee, Assert.Single(tacheApres.Realisations).Statut);
        Assert.Equal(0, tacheApres.ExecutionFaite);
        Assert.Equal(StatutTache.Disponible, tacheApres.Statut);
        Assert.Equal(150, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task F02_Refuser_NeToucheQueLaRealisationVisee()
    {
        // Arrange : tâche 2/3 Disponible, 2 réalisations de Léa en attente
        var lea = await InsererEnfant("Léa", solde: 150);
        var refusee = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var autre = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, executionMax: 3, executionFaite: 2,
            realisations: new[] { refusee, autre });

        // Act : refus de la première uniquement
        var reponse = await ClientParent.PostAsync($"/realisation/{refusee.Id}/refuser", null);

        // Assert : compteur 1/3, toujours Disponible, l'autre réalisation toujours en attente
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var tacheApres = await RelireTache(tache.Id);
        Assert.Equal(1, tacheApres.ExecutionFaite);
        Assert.Equal(StatutTache.Disponible, tacheApres.Statut);
        Assert.Equal(StatutRealisation.Refusee, tacheApres.Realisations.Single(r => r.Id == refusee.Id).Statut);
        Assert.Equal(StatutRealisation.DeclareeFaite, tacheApres.Realisations.Single(r => r.Id == autre.Id).Statut);
    }

    [Fact]
    public async Task F03_Refuser_TacheDesactivee_DecrementeMaisResteDesactivee()
    {
        // Arrange : tâche 1/1 mise hors saison après la déclaration, réalisation en attente
        var lea = await InsererEnfant("Léa", solde: 150);
        var attente = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, StatutTache.Desactivee,
            executionMax: 1, executionFaite: 1, realisations: attente);

        // Act
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/refuser", null);

        // Assert : compteur 0/1, mais une tâche hors saison n'est jamais réactivée par un refus
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var tacheApres = await RelireTache(tache.Id);
        Assert.Equal(0, tacheApres.ExecutionFaite);
        Assert.Equal(StatutTache.Desactivee, tacheApres.Statut);
    }

    [Fact]
    public async Task F04_Refuser_RealisationInexistante_Renvoie404()
    {
        // Arrange : une réalisation existe, mais on en refuse une autre (id inconnu)
        var (lea, tache, _) = await PreparerValidation();

        // Act
        var reponse = await ClientParent.PostAsync($"/realisation/{NouvelId()}/refuser", null);

        // Assert : 404, tâche et solde inchangés
        await AssertErreur(reponse, HttpStatusCode.NotFound, "Réalisation introuvable");
        await AssertTacheInchangee(tache);
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.DeclareeFaite, solde: 150);
    }

    [Fact]
    public async Task F05_Refuser_DeuxFois_Renvoie409EtNeDecrementeQuUneFois()
    {
        // Arrange : premier refus réussi (1/1 → 0/1)
        var (lea, tache, attente) = await PreparerValidation();
        var premier = await ClientParent.PostAsync($"/realisation/{attente.Id}/refuser", null);
        Assert.Equal(HttpStatusCode.OK, premier.StatusCode);

        // Act : deuxième refus de la même réalisation (double clic)
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/refuser", null);

        // Assert : 409, compteur à 0 et pas à -1
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Réalisation déjà validée ou refusée");
        Assert.Equal(0, (await RelireTache(tache.Id)).ExecutionFaite);
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.Refusee, solde: 150);
    }

    [Fact]
    public async Task F06_Refuser_RealisationValidee_Renvoie409()
    {
        // Arrange : la réalisation a déjà été validée
        var (lea, tache, attente) = await PreparerValidation(StatutRealisation.Validee);

        // Act
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/refuser", null);

        // Assert : 409, toujours validée, compteur et statut de la tâche inchangés
        await AssertErreur(reponse, HttpStatusCode.Conflict, "Réalisation déjà validée ou refusée");
        await AssertTacheInchangee(tache);
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.Validee, solde: 150);
    }

    [Fact]
    public async Task F07_Refuser_IdentifiantInvalide_Renvoie400()
    {
        // Arrange
        var (lea, tache, _) = await PreparerValidation();

        // Act
        var reponse = await ClientParent.PostAsync("/realisation/abc/refuser", null);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        await AssertTacheInchangee(tache);
        await AssertRealisationEtSolde(lea, tache, StatutRealisation.DeclareeFaite, solde: 150);
    }

    // Vérifie l'état des deux documents : statut de la réalisation et solde de l'enfant.
    private async Task AssertRealisationEtSolde(Enfant lea, Tache tache, StatutRealisation statutAttendu, int solde)
    {
        var realisation = Assert.Single((await RelireTache(tache.Id)).Realisations);
        Assert.Equal(statutAttendu, realisation.Statut);
        Assert.Equal(solde, (await RelireEnfant(lea.Id)).Solde);
    }
}
