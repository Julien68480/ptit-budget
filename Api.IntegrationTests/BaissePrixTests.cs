using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration de la routine de baisse de prix par inactivité (US2, FR403-135 et FR403-105),
/// déclenchée par POST /recompense/baisse-inactivite. Les identifiants B-xx renvoient aux scénarios
/// de la page Confluence « 8 - Tests ».
/// </summary>
public class BaissePrixTests : TestIntegration
{
    public BaissePrixTests(FabriqueApi fabrique) : base(fabrique) { }

    private const string Route = "/recompense/baisse-inactivite";

    // Arrange commun : « Soirée cinéma » (Commune, prix 40, baisse 5, plancher 30, délai d'inactivité 7 jours).
    private async Task<Recompense> InsererCinema(int prixActuel = 40,
        StatutRecompense statut = StatutRecompense.Disponible, params Achat[] achats)
    {
        var cinema = new Recompense
        {
            Titre = "Soirée cinéma", TypeRecompense = TypeRecompense.Commune,
            PrixMin = 30, PrixMax = 60, TauxDiminution = 5, DelaiInactiviteJours = 7,
            PrixActuel = prixActuel, Stock = 2, Statut = statut,
            Achats = achats.ToList(),
        };
        await Contexte.Recompenses.InsertOneAsync(cinema);
        return cinema;
    }

    // Achat déjà traité, daté d'il y a « ilYa » (le statut ne compte pas : seule la date de l'achat compte).
    private static Achat AchatDate(TimeSpan ilYa, string? enfantId = null)
    {
        var achat = Achat(enfantId ?? NouvelId(), prixPaye: 40, StatutAchat.Validee);
        achat.DateAchat = DateTime.UtcNow - ilYa;
        return achat;
    }

    private async Task<List<JsonElement>> Declencher()
    {
        var reponse = await ClientParent.PostAsync(Route, null);
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var baisses = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(baisses);
        return baisses;
    }

    [Fact]
    public async Task B01_Baisse_AucuneRecompense_RenvoieListeVide()
    {
        // Act
        var baisses = await Declencher();

        // Assert
        Assert.Empty(baisses);
    }

    [Fact]
    public async Task B02_Baisse_DernierAchatPlusAncienQueLeDelai_BaisseLePrix()
    {
        // Arrange : dernier achat il y a 8 jours (délai 7)
        var cinema = await InsererCinema(achats: AchatDate(TimeSpan.FromDays(8)));

        // Act
        var baisses = await Declencher();

        // Assert réponse : la baisse appliquée, au format { recompenseId, titre, enfantId, ancienPrix, nouveauPrix }
        var baisse = Assert.Single(baisses);
        Assert.Equal(new[] { "ancienPrix", "enfantId", "nouveauPrix", "recompenseId", "titre" },
            baisse.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(cinema.Id, baisse.GetProperty("recompenseId").GetString());
        Assert.Equal("Soirée cinéma", baisse.GetProperty("titre").GetString());
        Assert.Equal(JsonValueKind.Null, baisse.GetProperty("enfantId").ValueKind);   // Commune : pas d'enfant
        Assert.Equal(40, baisse.GetProperty("ancienPrix").GetInt32());
        Assert.Equal(35, baisse.GetProperty("nouveauPrix").GetInt32());

        // Assert base : prix baissé, rien d'autre ne change
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(35, apres.PrixActuel);
        Assert.Equal(2, apres.Stock);
        Assert.Equal(StatutRecompense.Disponible, apres.Statut);
        Assert.Single(apres.Achats);
    }

    [Fact]
    public async Task B03_Baisse_DernierAchatRecent_NeBaissePas()
    {
        // Arrange : un ancien achat (20 jours) mais aussi un achat récent (2 jours) : c'est le DERNIER qui compte
        var cinema = await InsererCinema(achats: new[] { AchatDate(TimeSpan.FromDays(20)), AchatDate(TimeSpan.FromDays(2)) });

        // Act
        var baisses = await Declencher();

        // Assert : rien n'est baissé
        Assert.Empty(baisses);
        Assert.Equal(40, (await RelireRecompense(cinema.Id)).PrixActuel);
    }

    [Fact]
    public async Task B04_Baisse_JamaisAchetee_BaisseLePrix()
    {
        // Arrange : aucune demande depuis la mise en place de la récompense
        var cinema = await InsererCinema();

        // Act
        var baisses = await Declencher();

        // Assert
        Assert.Equal(35, Assert.Single(baisses).GetProperty("nouveauPrix").GetInt32());
        Assert.Equal(35, (await RelireRecompense(cinema.Id)).PrixActuel);
    }

    [Theory]
    [InlineData(32, 30)]   // 32 - 5 = 27 passerait sous le plancher : bloqué à 30
    [InlineData(30, 30)]   // déjà au plancher : reste à 30
    public async Task B05_Baisse_AuPrixPlancher_NeDescendJamaisSousPrixMin(int prixActuel, int prixAttendu)
    {
        // Arrange (FR403-105) : récompense inactive, plancher 30
        var cinema = await InsererCinema(prixActuel);

        // Act
        var baisses = await Declencher();

        // Assert : jamais sous prix_min ; au plancher, rien n'est écrit ni annoncé
        Assert.Equal(prixAttendu, (await RelireRecompense(cinema.Id)).PrixActuel);
        if (prixActuel == prixAttendu)
            Assert.Empty(baisses);
        else
            Assert.Equal(prixAttendu, Assert.Single(baisses).GetProperty("nouveauPrix").GetInt32());
    }

    [Theory]
    [InlineData(StatutRecompense.Verrouillee)]   // achat en attente : la validation va relire le prix
    [InlineData(StatutRecompense.Desactivee)]    // hors saison : pas de marché
    public async Task B06_Baisse_RecompenseNonDisponible_EstIgnoree(StatutRecompense statut)
    {
        // Arrange : récompense inactive (jamais achetée), mais pas Disponible
        var cinema = await InsererCinema(statut: statut);

        // Act
        var baisses = await Declencher();

        // Assert : ni baisse annoncée, ni modification en base
        Assert.Empty(baisses);
        await AssertRecompenseInchangee(cinema);
    }

    [Fact]
    public async Task B07_Baisse_Individuelle_NeBaisseQueLEntreeDeLEnfantInactif()
    {
        // Arrange : « 30 min de tablette » ; Léa ne l'a pas achetée depuis 10 jours, Tom l'a achetée hier
        var lea = NouvelId();
        var tom = NouvelId();
        var tablette = new Recompense
        {
            Titre = "30 min de tablette", TypeRecompense = TypeRecompense.Individuelle,
            PrixMin = 10, PrixMax = 40, TauxDiminution = 2, DelaiInactiviteJours = 3,
            ParEnfant = new List<EtatRecompenseEnfant>
            {
                EtatPour(lea, prixActuel: 30, stock: 2),
                EtatPour(tom, prixActuel: 25, stock: 2),
            },
            Achats = new List<Achat> { AchatDate(TimeSpan.FromDays(10), lea), AchatDate(TimeSpan.FromDays(1), tom) },
        };
        await Contexte.Recompenses.InsertOneAsync(tablette);

        // Act
        var baisses = await Declencher();

        // Assert réponse : une seule baisse, pour Léa
        var baisse = Assert.Single(baisses);
        Assert.Equal(lea, baisse.GetProperty("enfantId").GetString());
        Assert.Equal(30, baisse.GetProperty("ancienPrix").GetInt32());
        Assert.Equal(28, baisse.GetProperty("nouveauPrix").GetInt32());

        // Assert base : l'entrée de Léa baisse, celle de Tom ne bouge pas
        var apres = await RelireRecompense(tablette.Id);
        Assert.Equal(28, apres.ParEnfant!.Single(e => e.EnfantId == lea).PrixActuel);
        Assert.Equal(25, apres.ParEnfant!.Single(e => e.EnfantId == tom).PrixActuel);
    }

    [Theory]
    [InlineData(0, true)]    // dernier achat il y a 7 jours pile (+ les quelques ms du test) : inactive
    [InlineData(1, false)]   // dernier achat il y a 7 jours moins 1 heure : encore active
    public async Task B08_Baisse_FrontiereDuDelai(int heuresAvantLeDelai, bool baisseAttendue)
    {
        // Arrange : délai 7 jours
        var cinema = await InsererCinema(achats: AchatDate(TimeSpan.FromDays(7) - TimeSpan.FromHours(heuresAvantLeDelai)));

        // Act
        var baisses = await Declencher();

        // Assert
        Assert.Equal(baisseAttendue ? 1 : 0, baisses.Count);
        Assert.Equal(baisseAttendue ? 35 : 40, (await RelireRecompense(cinema.Id)).PrixActuel);
    }
}
