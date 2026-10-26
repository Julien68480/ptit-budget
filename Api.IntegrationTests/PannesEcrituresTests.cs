using System.Net;
using Domain;
using Domain.Entites;

namespace Api.IntegrationTests;

/// <summary>
/// Tests des pannes entre deux écritures (retour de l'encadrant du 26/10/2026). Trois opérations
/// modifient deux documents sans transaction (pas de replica set, page 6) : acheter (solde puis
/// récompense), valider une réalisation (tâche puis solde), refuser un achat (récompense puis solde).
/// On fait tomber la SECONDE écriture en panne (FabriqueApiAvecPannes) et on vérifie que la première
/// est compensée : 500 neutre, état final identique à l'état initial, et l'action peut être refaite
/// une fois la panne passée.
/// Limite assumée (page 10) : si la base tombe aussi pendant la compensation, ou si le processus de
/// l'API s'arrête net entre les deux écritures, l'incohérence reste à corriger à la main.
/// Les identifiants PE-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class PannesEcrituresTests : TestIntegration, IClassFixture<FabriqueApiAvecPannes>
{
    private const string MessagePanne = "Service momentanément indisponible, réessayez plus tard.";

    private readonly InjecteurPannes _pannes;

    public PannesEcrituresTests(FabriqueApiAvecPannes fabrique) : base(fabrique)
    {
        // xUnit crée une instance par test, mais la fabrique est partagée : on repart sans panne.
        _pannes = fabrique.Pannes;
        _pannes.ToutDesarmer();
    }

    // ===== Acheter : débit du solde, puis réservation de la récompense =====

    [Fact]
    public async Task PE01_Acheter_PanneALaReservation_RembourseLeSolde()
    {
        // Arrange : Léa (100 points), « Soirée cinéma » à 40, stock 2 ; la réservation tombera en panne
        var lea = await InsererEnfant("Léa", solde: 100);
        var cinema = await InsererRecompenseCommune("Soirée cinéma", prixActuel: 40, stock: 2);
        _pannes.PanneALaReservation = true;

        // Act : le débit passe (60 points), puis la réservation échoue
        var reponse = await ClientEnfant(lea.Id).PostAsync($"/recompense/{cinema.Id}/acheter", null);

        // Assert : 500 neutre, Léa remboursée, récompense intacte
        await AssertErreur(reponse, HttpStatusCode.InternalServerError, MessagePanne);
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        await AssertRecompenseInchangee(cinema);
    }

    // ===== Valider une réalisation : tâche, puis crédit du solde =====

    private async Task<(Enfant Lea, Tache Tache, Realisation Attente)> PreparerRealisationEnAttente()
    {
        var lea = await InsererEnfant("Léa", solde: 150);
        var attente = Realisation(lea.Id, StatutRealisation.DeclareeFaite);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id, StatutTache.Verrouillee,
            executionMax: 1, executionFaite: 1, valeurBase: 10, realisations: attente);
        return (lea, tache, attente);
    }

    [Fact]
    public async Task PE02_ValiderRealisation_PanneAuCredit_RemetLaRealisationEnAttente()
    {
        // Arrange : le crédit tombera en panne
        var (lea, tache, attente) = await PreparerRealisationEnAttente();
        _pannes.PanneAuCredit = true;

        // Act : la réalisation passe Validee, puis le crédit échoue
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null);

        // Assert : 500 neutre ; réalisation de nouveau en attente, sans gain ; solde inchangé
        await AssertErreur(reponse, HttpStatusCode.InternalServerError, MessagePanne);
        var realisation = (await RelireTache(tache.Id)).Realisations.Single();
        Assert.Equal(StatutRealisation.DeclareeFaite, realisation.Statut);
        Assert.Null(realisation.GainTotal);
        Assert.Equal(150, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task PE03_ValiderRealisation_ApresLaPanne_LeParentPeutRevalider()
    {
        // Arrange : une première validation tombe en panne au crédit
        var (lea, tache, attente) = await PreparerRealisationEnAttente();
        _pannes.PanneAuCredit = true;
        await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null);

        // Act : la panne est passée, le parent réessaie
        _pannes.ToutDesarmer();
        var reponse = await ClientParent.PostAsync($"/realisation/{attente.Id}/valider", null);

        // Assert : validée, 10 points crédités une seule fois
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(StatutRealisation.Validee, (await RelireTache(tache.Id)).Realisations.Single().Statut);
        Assert.Equal(160, (await RelireEnfant(lea.Id)).Solde);
    }

    // ===== Refuser un achat : récompense, puis remboursement du solde =====

    private async Task<(Enfant Lea, Recompense Cinema, Achat Attente)> PreparerAchatEnAttente(TypeRecompense type)
    {
        var lea = await InsererEnfant("Léa", solde: 60);
        var attente = Achat(lea.Id, prixPaye: 40);
        var cinema = type == TypeRecompense.Commune
            ? new Recompense
            {
                Titre = "Soirée cinéma", TypeRecompense = TypeRecompense.Commune,
                PrixActuel = 40, Stock = 1, Statut = StatutRecompense.Verrouillee,
                Achats = new List<Achat> { attente },
            }
            : new Recompense
            {
                Titre = "30 min de tablette", TypeRecompense = TypeRecompense.Individuelle,
                ParEnfant = new List<EtatRecompenseEnfant> { EtatPour(lea.Id, prixActuel: 40, stock: 1, StatutRecompense.Verrouillee) },
                Achats = new List<Achat> { attente },
            };
        await Contexte.Recompenses.InsertOneAsync(cinema);
        return (lea, cinema, attente);
    }

    [Theory]
    [InlineData(TypeRecompense.Commune)]
    [InlineData(TypeRecompense.Individuelle)]
    public async Task PE04_RefuserAchat_PanneAuRemboursement_RemetLAchatEnAttente(TypeRecompense type)
    {
        // Arrange : le remboursement tombera en panne
        var (lea, recompense, attente) = await PreparerAchatEnAttente(type);
        _pannes.PanneAuCredit = true;

        // Act : l'achat passe Refusee (stock + 1, déverrouillage), puis le remboursement échoue
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);

        // Assert : 500 neutre ; achat de nouveau en attente, stock et verrou d'origine ; solde inchangé
        await AssertErreur(reponse, HttpStatusCode.InternalServerError, MessagePanne);
        await AssertRecompenseInchangee(recompense);
        Assert.Equal(StatutAchat.EnAttenteDeValidation, (await RelireRecompense(recompense.Id)).Achats.Single().Statut);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
    }

    [Fact]
    public async Task PE05_RefuserAchat_ApresLaPanne_LeParentPeutRefuserARembourser()
    {
        // Arrange : un premier refus tombe en panne au remboursement
        var (lea, cinema, attente) = await PreparerAchatEnAttente(TypeRecompense.Commune);
        _pannes.PanneAuCredit = true;
        await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);

        // Act : la panne est passée, le parent réessaie
        _pannes.ToutDesarmer();
        var reponse = await ClientParent.PostAsync($"/achat/{attente.Id}/refuser", null);

        // Assert : refusé, 40 points remboursés une seule fois, stock + 1 une seule fois
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(100, (await RelireEnfant(lea.Id)).Solde);
        var apres = await RelireRecompense(cinema.Id);
        Assert.Equal(2, apres.Stock);
        Assert.Equal(StatutRecompense.Disponible, apres.Statut);
        Assert.Equal(StatutAchat.Refusee, apres.Achats.Single().Statut);
    }
}
