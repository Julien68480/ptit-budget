using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;

namespace Api.IntegrationTests;

/// <summary>
/// Tests des grands montants (retour de l'encadrant du 26/10/2026) : bonus, solde et prix proches
/// de la limite d'un int (int.MaxValue = 2 147 483 647). Au-delà, une addition C# « déborde » sans
/// erreur (le résultat devient négatif) et un $inc MongoDB change le champ en entier 64 bits,
/// que l'API ne saurait plus relire. On vérifie qu'aucun montant ne déborde, ni dans la réponse ni en base.
/// Les identifiants GM-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class GrandsMontantsTests : TestIntegration
{
    // Nom complet : « Realisation » seul désigne ici l'outil d'Arrange de TestIntegration.
    private const int BonusMax = Domain.Entites.Realisation.BonusMax;

    public GrandsMontantsTests(FabriqueApi fabrique) : base(fabrique) { }

    // Arrange commun : Léa (solde au choix), « Ranger sa chambre » (valeur de base au choix,
    // limite 1/1 atteinte) et une réalisation de Léa en attente de validation.
    private async Task<(Enfant Lea, Tache Tache, Realisation Attente)> PreparerValidation(int solde, int valeurBase = 10)
    {
        var lea = await InsererEnfant("Léa", solde);
        var attente = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, StatutTache.Verrouillee,
            executionMax: 1, executionFaite: 1, titre: "Ranger sa chambre", valeurBase: valeurBase, realisations: attente);
        return (lea, tache, attente);
    }

    private Task<HttpResponseMessage> Valider(string realisationId, string body)
        => ClientParent.PostAsync($"/realisation/{realisationId}/valider",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

    // Vérifie que la validation refusée n'a rien modifié : réalisation en attente, sans gain, même solde.
    private async Task AssertRienNAChange(Enfant lea, Tache tache, Realisation attente, int solde)
    {
        var realisation = (await RelireTache(tache.Id)).Realisations.Single(r => r.Id == attente.Id);
        Assert.Equal(StatutRealisation.DeclareeFaite, realisation.Statut);
        Assert.Null(realisation.GainTotal);
        Assert.Equal(solde, (await RelireEnfant(lea.Id)).Solde);
    }

    // ===== Bonus parental =====

    [Fact]
    public async Task GM01_Valider_BonusMaximal_CrediteLeGainComplet()
    {
        // Arrange : solde 150, valeur de base 10
        var (lea, tache, attente) = await PreparerValidation(solde: 150);

        // Act : bonus égal au plafond (frontière incluse)
        var reponse = await Valider(attente.Id, $"{{ \"bonus\": {BonusMax} }}");

        // Assert : 150 + 10 + 1000, gain figé à 1010
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1160, corps.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(1160, (await RelireEnfant(lea.Id)).Solde);
        Assert.Equal(1010, (await RelireTache(tache.Id)).Realisations.Single().GainTotal);
    }

    [Fact]
    public async Task GM02_Valider_BonusAuDessusDuPlafond_Renvoie400SansRienModifier()
    {
        // Arrange
        var (lea, tache, attente) = await PreparerValidation(solde: 150);

        // Act : 1 point au-dessus du plafond (une faute de frappe du parent, 10000 au lieu de 10...)
        var reponse = await Valider(attente.Id, $"{{ \"bonus\": {BonusMax + 1} }}");

        // Assert
        await AssertErreur(reponse, HttpStatusCode.BadRequest, $"Le bonus ne peut pas dépasser {BonusMax} points.");
        await AssertRienNAChange(lea, tache, attente, solde: 150);
    }

    [Theory]
    [InlineData("2147483648")]              // int.MaxValue + 1
    [InlineData("99999999999999999999")]    // bien au-delà de tout entier 64 bits
    public async Task GM03_Valider_BonusHorsDesEntiers_Renvoie400SansRienModifier(string bonus)
    {
        // Arrange
        var (lea, tache, attente) = await PreparerValidation(solde: 150);

        // Act : body écrit à la main (un int C# ne peut pas contenir ces valeurs)
        var reponse = await Valider(attente.Id, $"{{ \"bonus\": {bonus} }}");

        // Assert : refusé dès la lecture du body, avant tout accès à la base
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
        await AssertRienNAChange(lea, tache, attente, solde: 150);
    }

    [Fact]
    public async Task GM04_Valider_ValeurDeBaseGigantesque_Renvoie500SansRienModifier()
    {
        // Arrange : valeur de base mal configurée en base (int.MaxValue) : valeur de base + bonus déborde
        var (lea, tache, attente) = await PreparerValidation(solde: 150, valeurBase: int.MaxValue);

        // Act
        var reponse = await Valider(attente.Id, "{ \"bonus\": 1 }");

        // Assert : erreur de configuration = erreur non prévue (500), jamais un gain négatif
        await AssertErreur(reponse, HttpStatusCode.InternalServerError, "Service momentanément indisponible, réessayez plus tard.");
        await AssertRienNAChange(lea, tache, attente, solde: 150);
    }

    // ===== Solde de l'enfant =====

    [Fact]
    public async Task GM05_Valider_SoldeAtteintExactementLeMaximum_Credite()
    {
        // Arrange : il manque exactement 10 points pour atteindre int.MaxValue
        var (lea, _, attente) = await PreparerValidation(solde: int.MaxValue - 10);

        // Act : gain de 10 (valeur de base, sans bonus)
        var reponse = await Valider(attente.Id, "{ }");

        // Assert : solde = int.MaxValue pile (frontière incluse), relisible par l'API
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(int.MaxValue, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task GM06_Valider_SoldeDepasseraitLeMaximum_Renvoie422SansRienModifier()
    {
        // Arrange : il ne manque que 5 points pour atteindre int.MaxValue
        var (lea, tache, attente) = await PreparerValidation(solde: int.MaxValue - 5);

        // Act : gain de 10
        var reponse = await Valider(attente.Id, "{ }");

        // Assert : règle métier (422) ; la réalisation, validée en premier, a été remise en attente
        await AssertErreur(reponse, HttpStatusCode.UnprocessableEntity, "Le solde de l'enfant dépasserait le maximum autorisé.");
        await AssertRienNAChange(lea, tache, attente, solde: int.MaxValue - 5);
    }

    // ===== Prix des récompenses =====

    [Fact]
    public async Task GM07_Acheter_PrixMaximal_DebiteToutLeSolde()
    {
        // Arrange : solde et prix au maximum d'un int
        var lea = await InsererEnfant("Léa", solde: int.MaxValue);
        var voyage = await InsererRecompenseCommune("Voyage", prixActuel: int.MaxValue, stock: 1);

        // Act
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{voyage.Id}/acheter", null);

        // Assert : solde à 0, achat au prix figé
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(0, (await RelireEnfant(lea.Id)).Solde);
        Assert.Equal(int.MaxValue, (await RelireRecompense(voyage.Id)).Achats.Single().PrixPaye);
    }

    [Fact]
    public async Task GM08_ValiderAchat_HausseAuDelaDesEntiers_PlafonneAuPrixMax()
    {
        // Arrange : prix_actuel + taux_augmentation dépasse int.MaxValue
        var lea = await InsererEnfant("Léa", solde: 0);
        var attente = Achat(lea.Id, prixPaye: int.MaxValue - 1);
        var voyage = new Recompense
        {
            Titre = "Voyage", TypeRecompense = TypeRecompense.Commune,
            PrixMin = 1, PrixMax = int.MaxValue, TauxAugmentation = 1000,
            PrixActuel = int.MaxValue - 1, Stock = 0, Statut = StatutRecompense.Verrouillee,
            Achats = new List<Achat> { attente },
        };
        await Contexte.Recompenses.InsertOneAsync(voyage);

        // Act
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/valider", null);

        // Assert : prix plafonné à prix_max, jamais négatif
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(int.MaxValue, corps.GetProperty("nouveauPrix").GetInt32());
        Assert.Equal(int.MaxValue, (await RelireRecompense(voyage.Id)).PrixActuel);
    }
}
