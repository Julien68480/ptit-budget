using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;
using Infrastructure.Seed;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration du jeu de données initial de production (FR403-985) : la famille de
/// démonstration (Julien, Arya, Hanaé) créée au premier démarrage sur une base vide.
/// L'API de test tourne en environnement Testing : le seed n'y est jamais lancé au démarrage,
/// chaque test l'appelle lui-même, puis vérifie l'état de la base et ce que voient les comptes
/// par les vraies routes (login, GET /tache, GET /recompense).
/// Les identifiants J-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class JeuDeDonneesProdTests : TestIntegration
{
    // Mots de passe de test : dans la vraie prod, ils viennent de .env.prod.
    private const string MdpJulien = "mdp-julien-test";
    private const string MdpArya = "mdp-arya-test";
    private const string MdpHanae = "mdp-hanae-test";

    public JeuDeDonneesProdTests(FabriqueApi fabrique) : base(fabrique) { }

    // Configuration en mémoire, comme si les variables venaient de .env.prod.
    // Une valeur null retire la variable (cas « oubliée dans .env.prod »).
    private static IConfiguration Configuration(string? julien = MdpJulien, string? arya = MdpArya, string? hanae = MdpHanae)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MDP_PROD_JULIEN"] = julien,
                ["MDP_PROD_ARYA"] = arya,
                ["MDP_PROD_HANAE"] = hanae,
            })
            .Build();

    private Task Initialiser(IConfiguration? configuration = null)
        => JeuDeDonneesProd.InitialiserSiVide(Contexte, Hacheur, configuration ?? Configuration());

    // Se connecte par la vraie route et renvoie un client qui présente le token reçu.
    private async Task<HttpClient> SeConnecter(string pseudo, string mdp)
    {
        var reponse = await Client.PostAsJsonAsync("/auth/login", new { pseudo, mdp });
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        return ClientAvecToken(corps.GetProperty("token").GetString()!);
    }

    private async Task<Utilisateur> Utilisateur(string pseudo)
        => await Contexte.Utilisateurs.Find(u => u.Pseudo == pseudo).SingleAsync();

    private static async Task<HashSet<string>> IdsRenvoyes(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        return corps.EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToHashSet();
    }

    [Fact]
    public async Task J01_BaseVide_CreeLaFamilleEtChacunPeutSeConnecter()
    {
        // Act
        await Initialiser();

        // Assert : exactement 3 comptes, avec le bon rôle et le solde de départ des enfants
        Assert.Equal(3, await Contexte.Utilisateurs.CountDocumentsAsync(FilterDefinition<Utilisateur>.Empty));
        Assert.IsType<Parent>(await Utilisateur("julien"));
        var arya = Assert.IsType<Enfant>(await Utilisateur("arya"));
        var hanae = Assert.IsType<Enfant>(await Utilisateur("hanae"));
        Assert.Equal(20, arya.Solde);
        Assert.Equal(20, hanae.Solde);
        Assert.Equal("Hanaé", hanae.Prenom);

        // Assert : chacun se connecte avec le mot de passe de la configuration (SeConnecter vérifie le 200)
        await SeConnecter("julien", MdpJulien);
        await SeConnecter("arya", MdpArya);
        await SeConnecter("hanae", MdpHanae);
    }

    [Fact]
    public async Task J02_MotsDePasse_StockesHachesJamaisEnClair()
    {
        // Act
        await Initialiser();

        // Assert : en base, une empreinte que le vrai hacheur reconnaît, jamais le mot de passe lui-même
        foreach (var (pseudo, mdp) in new[] { ("julien", MdpJulien), ("arya", MdpArya), ("hanae", MdpHanae) })
        {
            var utilisateur = await Utilisateur(pseudo);
            Assert.NotEqual(mdp, utilisateur.Mdp);
            Assert.DoesNotContain(mdp, utilisateur.Mdp);
            Assert.True(Hacheur.Verifier(utilisateur.Mdp, mdp));
        }
    }

    [Fact]
    public async Task J03_Taches_ChaqueEnfantVoitLesSiennesEtLesCommunesSeulement()
    {
        // Arrange
        await Initialiser();
        var taches = await Contexte.Taches.Find(FilterDefinition<Tache>.Empty).ToListAsync();

        foreach (var (pseudo, mdp) in new[] { ("arya", MdpArya), ("hanae", MdpHanae) })
        {
            var enfant = await Utilisateur(pseudo);
            var attendues = taches.Where(t => t.TypeTache == TypeTache.Commune || t.EnfantId == enfant.Id)
                                  .Select(t => t.Id).ToHashSet();

            // Act
            var client = await SeConnecter(pseudo, mdp);
            var visibles = await IdsRenvoyes(await client.GetAsync("/tache"));

            // Assert : ses Individuelles + toutes les Communes, rien de l'autre enfant ;
            // le jeu contient bien des deux sortes pour chaque enfant
            Assert.Equal(attendues, visibles);
            Assert.Contains(taches, t => t.TypeTache == TypeTache.Individuelle && t.EnfantId == enfant.Id);
            Assert.Contains(taches, t => t.TypeTache == TypeTache.Commune);
        }
    }

    [Fact]
    public async Task J04_Recompenses_ChaqueEnfantVoitLesSiennesEtLesCommunesSeulement()
    {
        // Arrange
        await Initialiser();
        var recompenses = await Contexte.Recompenses.Find(FilterDefinition<Recompense>.Empty).ToListAsync();

        foreach (var (pseudo, mdp) in new[] { ("arya", MdpArya), ("hanae", MdpHanae) })
        {
            var enfant = await Utilisateur(pseudo);
            var attendues = recompenses
                .Where(r => r.TypeRecompense == TypeRecompense.Commune || r.ParEnfant!.Any(e => e.EnfantId == enfant.Id))
                .Select(r => r.Id).ToHashSet();

            // Act
            var client = await SeConnecter(pseudo, mdp);
            var visibles = await IdsRenvoyes(await client.GetAsync("/recompense"));

            // Assert : ses Individuelles + toutes les Communes ; le jeu contient une Individuelle
            // réservée à cet enfant (invisible pour l'autre)
            Assert.Equal(attendues, visibles);
            Assert.Contains(recompenses, r => r.TypeRecompense == TypeRecompense.Individuelle
                                              && r.ParEnfant!.Count == 1 && r.ParEnfant[0].EnfantId == enfant.Id);
        }
    }

    [Fact]
    public async Task J05_Contenu_ToutEstDisponibleSansHistorique()
    {
        // Act
        await Initialiser();

        // Assert : une base « propre » pour la démo, rien de verrouillé ni en attente
        var enfants = (await Contexte.Enfants.Find(FilterDefinition<Enfant>.Empty).ToListAsync()).Select(e => e.Id).ToHashSet();
        var taches = await Contexte.Taches.Find(FilterDefinition<Tache>.Empty).ToListAsync();
        var recompenses = await Contexte.Recompenses.Find(FilterDefinition<Recompense>.Empty).ToListAsync();
        Assert.True(taches.Count >= 8);
        Assert.True(recompenses.Count >= 6);

        Assert.All(taches, t =>
        {
            Assert.Equal(StatutTache.Disponible, t.Statut);
            Assert.Equal(0, t.ExecutionFaite);
            Assert.Empty(t.Realisations);
            Assert.True(t.ValeurBase > 0 && t.ExecutionMax > 0);
            if (t.TypeTache == TypeTache.Individuelle) Assert.Contains(t.EnfantId!, enfants);
            else Assert.Null(t.EnfantId);
        });

        Assert.All(recompenses, r =>
        {
            Assert.Empty(r.Achats);
            Assert.InRange(r.PrixMin, 1, r.PrixMax);
            if (r.TypeRecompense == TypeRecompense.Commune)
            {
                Assert.Equal(StatutRecompense.Disponible, r.Statut);
                Assert.InRange(r.PrixActuel!.Value, r.PrixMin, r.PrixMax);
                Assert.Equal(r.StockMax, r.Stock);
                Assert.Null(r.ParEnfant);
            }
            else
            {
                Assert.NotEmpty(r.ParEnfant!);
                Assert.All(r.ParEnfant!, e =>
                {
                    Assert.Contains(e.EnfantId, enfants);
                    Assert.Equal(StatutRecompense.Disponible, e.Statut);
                    Assert.InRange(e.PrixActuel, r.PrixMin, r.PrixMax);
                    Assert.Equal(r.StockMax, e.Stock);
                });
            }
        });
    }

    [Fact]
    public async Task J06_BaseDejaRemplie_NeModifieRien()
    {
        // Arrange : un vrai compte existe déjà (prod en service)
        await InsererUtilisateur(Role.Parent, "julien", "ancien-mdp-123");

        // Act : redémarrage de l'API, puis un second redémarrage
        await Initialiser();
        await Initialiser();

        // Assert : rien ajouté, et le mot de passe existant n'est pas écrasé
        Assert.Equal(1, await Contexte.Utilisateurs.CountDocumentsAsync(FilterDefinition<Utilisateur>.Empty));
        Assert.Equal(0, await Contexte.Taches.CountDocumentsAsync(FilterDefinition<Tache>.Empty));
        Assert.Equal(0, await Contexte.Recompenses.CountDocumentsAsync(FilterDefinition<Recompense>.Empty));
        Assert.True(Hacheur.Verifier((await Utilisateur("julien")).Mdp, "ancien-mdp-123"));
    }

    [Fact]
    public async Task J07_SecondDemarrage_NeDupliqueRien()
    {
        // Arrange : premier démarrage sur base vide
        await Initialiser();
        var taches = await Contexte.Taches.CountDocumentsAsync(FilterDefinition<Tache>.Empty);
        var recompenses = await Contexte.Recompenses.CountDocumentsAsync(FilterDefinition<Recompense>.Empty);

        // Act : redémarrage
        await Initialiser();

        // Assert
        Assert.Equal(3, await Contexte.Utilisateurs.CountDocumentsAsync(FilterDefinition<Utilisateur>.Empty));
        Assert.Equal(taches, await Contexte.Taches.CountDocumentsAsync(FilterDefinition<Tache>.Empty));
        Assert.Equal(recompenses, await Contexte.Recompenses.CountDocumentsAsync(FilterDefinition<Recompense>.Empty));
    }

    [Theory]
    [InlineData(null, MdpArya, MdpHanae, "MDP_PROD_JULIEN")]   // oubliée dans .env.prod
    [InlineData(MdpJulien, "", MdpHanae, "MDP_PROD_ARYA")]     // présente mais vide
    [InlineData(MdpJulien, MdpArya, "court", "MDP_PROD_HANAE")] // moins de 8 caractères (règle de POST /enfant)
    public async Task J08_MotDePasseManquantOuTropCourt_RefuseEtBaseIntacte(
        string? julien, string? arya, string? hanae, string variableAttendue)
    {
        // Act : l'exception fera échouer le démarrage de l'API, donc le job deploy (--wait)
        var erreur = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Initialiser(Configuration(julien, arya, hanae)));

        // Assert : le message nomme la variable (jamais sa valeur), et rien n'a été inséré
        Assert.Contains(variableAttendue, erreur.Message);
        Assert.Equal(0, await Contexte.Utilisateurs.CountDocumentsAsync(FilterDefinition<Utilisateur>.Empty));
        Assert.Equal(0, await Contexte.Taches.CountDocumentsAsync(FilterDefinition<Tache>.Empty));
        Assert.Equal(0, await Contexte.Recompenses.CountDocumentsAsync(FilterDefinition<Recompense>.Empty));
    }
}
