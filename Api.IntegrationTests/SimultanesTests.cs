using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;

namespace Api.IntegrationTests;

/// <summary>
/// Tests des appels simultanés (retour de l'encadrant du 26/10/2026) : plusieurs requêtes lancées
/// en même temps sur la même ressource (double clic, deux enfants, deux parents...). Chaque action
/// conditionnelle est un findOneAndUpdate atomique : MongoDB n'en laisse passer qu'autant que la règle
/// le permet, les autres reçoivent l'erreur métier, et l'état final reste cohérent (pas de double crédit,
/// pas de stock négatif, pas de solde négatif, perdants remboursés).
/// Les identifiants SI-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class SimultanesTests : TestIntegration
{
    // Nombre de requêtes lancées en même temps dans chaque test.
    private const int NombreAppels = 10;

    public SimultanesTests(FabriqueApi fabrique) : base(fabrique) { }

    // Lance toutes les requêtes SANS attendre la précédente (Task.WhenAll), puis renvoie leurs codes HTTP.
    private static async Task<HttpStatusCode[]> EnMemeTemps(IEnumerable<Func<Task<HttpResponseMessage>>> appels)
    {
        var reponses = await Task.WhenAll(appels.Select(appel => appel()));
        return reponses.Select(r => r.StatusCode).ToArray();
    }

    private static IEnumerable<Func<Task<HttpResponseMessage>>> Repeter(int fois, Func<Task<HttpResponseMessage>> appel)
        => Enumerable.Repeat(appel, fois);

    private static int Compter(HttpStatusCode[] codes, HttpStatusCode code) => codes.Count(c => c == code);

    // ===== US1 : déclarer, valider, refuser =====

    [Fact]
    public async Task SI01_Declarer_Individuelle_10FoisEnMemeTemps_RespecteLaLimite()
    {
        // Arrange : « Débarrasser la table », limite 3, compteur à 0
        var lea = await InsererEnfant("Léa");
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, executionMax: 3);
        var client = ClientEnfant(lea.Id);

        // Act : 10 déclarations simultanées (l'enfant tape 10 fois sur le bouton)
        var codes = await EnMemeTemps(Repeter(NombreAppels, () => client.PostAsync($"/tache/{tache.Id}/declarer", null)));

        // Assert : exactement 3 acceptées, les 7 autres « limite atteinte » (422)
        Assert.Equal(3, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(NombreAppels - 3, Compter(codes, HttpStatusCode.UnprocessableEntity));
        var apres = await RelireTache(tache.Id);
        Assert.Equal(3, apres.ExecutionFaite);
        Assert.Equal(3, apres.Realisations.Count);
        Assert.Equal(StatutTache.Verrouillee, apres.Statut);
    }

    [Fact]
    public async Task SI02_Declarer_Commune_DeuxEnfantsEnMemeTemps_UnSeulGagne()
    {
        // Arrange : « Sortir les poubelles », Commune, limite 1 partagée
        var lea = await InsererEnfant("Léa");
        var tom = await InsererEnfant("Tom");
        var tache = await InsererTache(TypeTache.Commune, enfantId: null, executionMax: 1);
        var clientLea = ClientEnfant(lea.Id);
        var clientTom = ClientEnfant(tom.Id);

        // Act : 5 déclarations de chaque enfant, toutes en même temps
        var codes = await EnMemeTemps(
            Repeter(NombreAppels / 2, () => clientLea.PostAsync($"/tache/{tache.Id}/declarer", null))
            .Concat(Repeter(NombreAppels / 2, () => clientTom.PostAsync($"/tache/{tache.Id}/declarer", null))));

        // Assert : une seule déclaration, les autres « déjà déclarée » (409)
        Assert.Equal(1, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(NombreAppels - 1, Compter(codes, HttpStatusCode.Conflict));
        var apres = await RelireTache(tache.Id);
        Assert.Equal(1, apres.ExecutionFaite);
        Assert.Single(apres.Realisations);
        Assert.Equal(StatutTache.Verrouillee, apres.Statut);
    }

    // Arrange commun : Léa (solde 150), tâche de valeur 10 (limite 1/1), une réalisation en attente.
    private async Task<(Enfant Lea, Tache Tache, Realisation Attente)> PreparerRealisationEnAttente()
    {
        var lea = await InsererEnfant("Léa", solde: 150);
        var attente = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, StatutTache.Verrouillee,
            executionMax: 1, executionFaite: 1, valeurBase: 10, realisations: attente);
        return (lea, tache, attente);
    }

    [Fact]
    public async Task SI03_ValiderRealisation_10FoisEnMemeTemps_CrediteUneSeuleFois()
    {
        // Arrange
        var (lea, tache, attente) = await PreparerRealisationEnAttente();

        // Act : 10 validations simultanées (double clic, ou deux parents)
        var codes = await EnMemeTemps(Repeter(NombreAppels,
            () => ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null)));

        // Assert : une validation, 9 « déjà traitée » (409), 10 points crédités une seule fois
        Assert.Equal(1, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(NombreAppels - 1, Compter(codes, HttpStatusCode.Conflict));
        Assert.Equal(160, (await RelireEnfant(lea.Id)).Solde);
        Assert.Equal(StatutRealisation.Validee, (await RelireTache(tache.Id)).Realisations.Single().Statut);
    }

    [Fact]
    public async Task SI04_ValiderEtRefuser_EnMemeTemps_UneSeuleDecisionCoherente()
    {
        // Arrange
        var (lea, tache, attente) = await PreparerRealisationEnAttente();

        // Act : 5 validations et 5 refus de la même réalisation, en même temps
        var codes = await EnMemeTemps(
            Repeter(NombreAppels / 2, () => ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null))
            .Concat(Repeter(NombreAppels / 2, () => ClientParent.PostAsync($"/realisation/{attente.Id}/refuser", null))));

        // Assert : une seule décision gagne, les autres sont « déjà traitée » (409)
        Assert.Equal(1, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(NombreAppels - 1, Compter(codes, HttpStatusCode.Conflict));

        // ... et l'état final correspond à CETTE décision, jamais un mélange des deux
        var apres = await RelireTache(tache.Id);
        var solde = (await RelireEnfant(lea.Id)).Solde;
        if (apres.Realisations.Single().Statut == StatutRealisation.Validee)
        {
            Assert.Equal(160, solde);              // crédité
            Assert.Equal(1, apres.ExecutionFaite);  // compteur inchangé
        }
        else
        {
            Assert.Equal(StatutRealisation.Refusee, apres.Realisations.Single().Statut);
            Assert.Equal(150, solde);              // rien crédité
            Assert.Equal(0, apres.ExecutionFaite);  // compteur décrémenté une seule fois
            Assert.Equal(StatutTache.Disponible, apres.Statut);
        }
    }

    // ===== US2 : acheter, valider, refuser =====

    [Fact]
    public async Task SI05_Acheter_Commune_10EnfantsEnMemeTemps_UnSeulAchatEtPerdantsRembourses()
    {
        // Arrange : 10 enfants à 100 points, « Soirée cinéma » Commune à 40 points, stock 5
        var enfants = new List<Enfant>();
        for (var i = 0; i < NombreAppels; i++)
            enfants.Add(await InsererEnfant($"Enfant{i}", solde: 100));
        var cinema = await InsererRecompenseCommune("Soirée cinéma", prixActuel: 40, stock: 5);

        // Act : les 10 enfants achètent en même temps
        var codes = await EnMemeTemps(enfants.Select(e =>
        {
            var client = ClientEnfant(e.Id);
            return (Func<Task<HttpResponseMessage>>)(() => client.PostAsync($"/recompense/{cinema.Id}/acheter", null));
        }));

        // Assert : un seul achat (la récompense est verrouillée par le premier), 9 « en cours d'achat » (409)
        Assert.Equal(1, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(NombreAppels - 1, Compter(codes, HttpStatusCode.Conflict));
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(4, apres.Stock);
        Assert.Equal(StatutRecompense.Verrouillee, apres.Statut);
        var achat = Assert.Single(apres.Achats);

        // Seul l'acheteur a payé : les 9 perdants, débités puis remboursés, ont retrouvé 100 points
        foreach (var enfant in enfants)
            Assert.Equal(enfant.Id == achat.EnfantId ? 60 : 100, (await RelireEnfant(enfant.Id)).Solde);
    }

    [Fact]
    public async Task SI06_Acheter_PlusieursRecompensesEnMemeTemps_SoldeJamaisNegatif()
    {
        // Arrange : Léa a 30 points ; 5 récompenses différentes à 20 points (une seule est abordable)
        var lea = await InsererEnfant("Léa", solde: 30);
        var recompenses = new List<Recompense>();
        for (var i = 0; i < 5; i++)
            recompenses.Add(await InsererRecompenseCommune($"Récompense {i}", prixActuel: 20, stock: 1));
        var client = ClientEnfant(lea.Id);

        // Act : les 5 achats partent en même temps
        var codes = await EnMemeTemps(recompenses.Select(r =>
            (Func<Task<HttpResponseMessage>>)(() => client.PostAsync($"/recompense/{r.Id}/acheter", null))));

        // Assert : le débit conditionnel n'en laisse passer qu'un, les autres « solde insuffisant » (422)
        Assert.Equal(1, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(4, Compter(codes, HttpStatusCode.UnprocessableEntity));
        Assert.Equal(10, (await RelireEnfant(lea.Id)).Solde);
        var achats = new List<Achat>();
        foreach (var r in recompenses)
            achats.AddRange((await RelireRecompense(r.Id)).Achats);
        Assert.Single(achats);
    }

    // Arrange commun : Léa (solde 60), « Soirée cinéma » Commune verrouillée par un achat de Léa à 40.
    private async Task<(Enfant Lea, Recompense Cinema, Achat Attente)> PreparerAchatEnAttente()
    {
        var lea = await InsererEnfant("Léa", solde: 60);
        var attente = Achat(lea.Id, prixPaye: 40);
        var cinema = new Recompense
        {
            Titre = "Soirée cinéma", TypeRecompense = TypeRecompense.Commune,
            PrixMin = 30, PrixMax = 60, TauxAugmentation = 5,
            PrixActuel = 40, Stock = 1, Statut = StatutRecompense.Verrouillee,
            Achats = new List<Achat> { attente },
        };
        await Contexte.Recompenses.InsertOneAsync(cinema);
        return (lea, cinema, attente);
    }

    [Fact]
    public async Task SI07_ValiderAchat_10FoisEnMemeTemps_AugmenteLePrixUneSeuleFois()
    {
        // Arrange
        var (lea, cinema, attente) = await PreparerAchatEnAttente();

        // Act
        var codes = await EnMemeTemps(Repeter(NombreAppels,
            () => ClientParent.PostAsync($"/achat/{attente.Id}/valider", null)));

        // Assert : une validation, 9 « déjà traité » (409) ; prix 40 + 5 une seule fois
        Assert.Equal(1, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(NombreAppels - 1, Compter(codes, HttpStatusCode.Conflict));
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(45, apres.PrixActuel);
        Assert.Equal(StatutAchat.Validee, apres.Achats.Single().Statut);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task SI08_RefuserAchat_10FoisEnMemeTemps_RembourseUneSeuleFois()
    {
        // Arrange
        var (lea, cinema, attente) = await PreparerAchatEnAttente();

        // Act
        var codes = await EnMemeTemps(Repeter(NombreAppels,
            () => ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null)));

        // Assert : un refus, 9 « déjà traité » (409) ; 40 points remboursés et stock + 1 une seule fois
        Assert.Equal(1, Compter(codes, HttpStatusCode.OK));
        Assert.Equal(NombreAppels - 1, Compter(codes, HttpStatusCode.Conflict));
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(2, apres.Stock);
        Assert.Equal(StatutRecompense.Disponible, apres.Statut);
        Assert.Equal(StatutAchat.Refusee, apres.Achats.Single().Statut);
    }
}
