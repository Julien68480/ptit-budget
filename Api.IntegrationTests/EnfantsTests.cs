using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration de POST /enfant (étape 9) : le parent crée le compte d'un enfant.
/// Les identifiants N-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// Règles (décision du 14/10/2026) : pseudo normalisé de 3 à 20 caractères [a-z0-9_-] ;
/// mot de passe de 8 caractères minimum et 72 octets maximum (limite de bcrypt).
/// </summary>
public class EnfantsTests : TestIntegration
{
    private const string MessagePseudoPris = "Ce pseudo est déjà utilisé";

    public EnfantsTests(FabriqueApi fabrique) : base(fabrique) { }

    private Task<HttpResponseMessage> Creer(string pseudo = "leo", string mdp = "dragon123", string nom = "Simon", string prenom = "Léo")
        => ClientParent.PostAsJsonAsync("/enfant", new { pseudo, mdp, nom, prenom });

    private async Task<long> NombreUtilisateurs()
        => await Contexte.Utilisateurs.CountDocumentsAsync(FilterDefinition<Utilisateur>.Empty);

    private static void AssertRefus400(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task N01_Creer_RenvoieLeContratEtEnregistreUnEnfantAuMotDePasseHache()
    {
        // Act : pseudo avec majuscule et espaces autour
        var reponse = await Creer(pseudo: "  Leo ");

        // Assert réponse : 201, exactement les champs de la page 5 (jamais le mot de passe ni son empreinte)
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        var champs = corps.EnumerateObject().Select(c => c.Name).OrderBy(n => n);
        Assert.Equal(new[] { "id", "nom", "prenom", "pseudo", "solde" }, champs);
        Assert.Equal("leo", corps.GetProperty("pseudo").GetString());
        Assert.Equal("Simon", corps.GetProperty("nom").GetString());
        Assert.Equal("Léo", corps.GetProperty("prenom").GetString());
        Assert.Equal(0, corps.GetProperty("solde").GetInt32());

        // Assert base : un seul compte, un Enfant, pseudo normalisé, mot de passe haché (jamais en clair)
        var enregistre = Assert.IsType<Enfant>(await Contexte.Utilisateurs.Find(FilterDefinition<Utilisateur>.Empty).SingleAsync());
        Assert.Equal(corps.GetProperty("id").GetString(), enregistre.Id);
        Assert.Equal("leo", enregistre.Pseudo);
        Assert.Equal(0, enregistre.Solde);
        Assert.NotEqual("dragon123", enregistre.Mdp);
        Assert.True(Hacheur.Verifier(enregistre.Mdp, "dragon123"));
    }

    [Fact]
    public async Task N02_EnfantCree_PeutSeConnecter()
    {
        // Arrange
        var creation = await (await Creer(pseudo: "Leo")).Content.ReadFromJsonAsync<JsonElement>();

        // Act : même normalisation et même hachage qu'au login
        var login = await Client.PostAsJsonAsync("/auth/login", new { pseudo = "leo", mdp = "dragon123" });

        // Assert
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var corps = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Enfant", corps.GetProperty("role").GetString());
        Assert.Equal(creation.GetProperty("id").GetString(), corps.GetProperty("id").GetString());
    }

    [Fact]
    public async Task N03_Creer_RoleEtSoldeEnvoyesParLeClient_SontIgnores()
    {
        // Act : assignation de masse, le client glisse des champs qu'il n'a pas le droit de choisir
        var reponse = await ClientParent.PostAsJsonAsync("/enfant",
            new { pseudo = "leo", mdp = "dragon123", nom = "Simon", prenom = "Léo", role = "Parent", solde = 1000 });

        // Assert : rôle et solde décidés par le serveur
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var enregistre = Assert.IsType<Enfant>(await Contexte.Utilisateurs.Find(FilterDefinition<Utilisateur>.Empty).SingleAsync());
        Assert.Equal(0, enregistre.Solde);
    }

    [Theory]
    [InlineData("arya")]       // exactement le même
    [InlineData(" ARYA ")]     // le même après normalisation
    public async Task N04_Creer_PseudoDejaPris_Renvoie409SansRienModifier(string pseudo)
    {
        // Arrange
        var arya = await InsererUtilisateur(Role.Enfant, "arya", "chat123");

        // Act
        var reponse = await Creer(pseudo: pseudo);

        // Assert : 409, aucun compte créé, le compte existant est intact
        await AssertErreur(reponse, HttpStatusCode.Conflict, MessagePseudoPris);
        var existant = await Contexte.Utilisateurs.Find(u => u.Id == arya.Id).SingleAsync();
        Assert.Equal(1, await NombreUtilisateurs());
        Assert.Equal(arya.Mdp, existant.Mdp);
    }

    [Fact]
    public async Task N05_Creer_PseudoDejaPrisParLeParent_Renvoie409()
    {
        // Arrange : parents et enfants partagent les mêmes pseudos (sinon le login ne saurait pas qui choisir)
        await InsererUtilisateur(Role.Parent, "julien", "papa4567");

        // Act + Assert
        await AssertErreur(await Creer(pseudo: "julien"), HttpStatusCode.Conflict, MessagePseudoPris);
        Assert.Equal(1, await NombreUtilisateurs());
    }

    [Fact]
    public async Task N06_DeuxCreationsSimultanees_UneSeuleReussit()
    {
        // Act : deux requêtes en même temps pour le même pseudo. Une recherche préalable ne suffirait pas
        // (les deux ne trouvent rien, puis insèrent) : seul l'index unique de MongoDB l'empêche.
        var reponses = await Task.WhenAll(Creer(prenom: "Léo"), Creer(prenom: "Léon"));

        // Assert : une création, un conflit, un seul compte en base
        var codes = reponses.Select(r => r.StatusCode).OrderBy(c => c);
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, codes);
        Assert.Equal(1, await NombreUtilisateurs());
    }

    [Fact]
    public async Task N07_EnfantConnecte_Renvoie403SansRienCreer()
    {
        // Act : un enfant tente de créer un compte
        var reponse = await ClientEnfant(NouvelId()).PostAsJsonAsync("/enfant",
            new { pseudo = "leo", mdp = "dragon123", nom = "Simon", prenom = "Léo" });

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
        Assert.Equal(0, await NombreUtilisateurs());
    }

    [Theory]
    [InlineData("{\"mdp\":\"dragon123\",\"nom\":\"Simon\",\"prenom\":\"Léo\"}")]                 // pseudo absent
    [InlineData("{\"pseudo\":\"leo\",\"nom\":\"Simon\",\"prenom\":\"Léo\"}")]                    // mdp absent
    [InlineData("{\"pseudo\":\"leo\",\"mdp\":\"dragon123\",\"prenom\":\"Léo\"}")]                // nom absent
    [InlineData("{\"pseudo\":\"leo\",\"mdp\":\"dragon123\",\"nom\":\"Simon\"}")]                 // prenom absent
    [InlineData("{\"pseudo\":\"\",\"mdp\":\"dragon123\",\"nom\":\"Simon\",\"prenom\":\"Léo\"}")] // vide
    [InlineData("{\"pseudo\":\"leo\",\"mdp\":\"dragon123\",\"nom\":\"   \",\"prenom\":\"Léo\"}")] // espaces
    public async Task N08_Creer_ChampManquantOuVide_Renvoie400(string body)
    {
        var reponse = await ClientParent.PostAsync("/enfant", new StringContent(body, Encoding.UTF8, "application/json"));

        AssertRefus400(reponse);
        Assert.Equal(0, await NombreUtilisateurs());
    }

    [Theory]
    [InlineData("abc1234", HttpStatusCode.BadRequest)]   // 7 caractères : trop court
    [InlineData("abcd1234", HttpStatusCode.Created)]     // 8 caractères : limite basse acceptée
    public async Task N09_Creer_LongueurMinimaleDuMotDePasse(string mdp, HttpStatusCode attendu)
    {
        var reponse = await Creer(mdp: mdp);

        Assert.Equal(attendu, reponse.StatusCode);
        Assert.Equal(attendu == HttpStatusCode.Created ? 1 : 0, await NombreUtilisateurs());
    }

    [Theory]
    [InlineData(72, "a", HttpStatusCode.Created)]       // 72 octets : limite haute acceptée
    [InlineData(73, "a", HttpStatusCode.BadRequest)]    // 73 octets : bcrypt ignorerait la fin
    [InlineData(19, "😀", HttpStatusCode.BadRequest)]  // 19 caractères mais 76 octets (4 par émoji)
    public async Task N10_Creer_MotDePasseLimiteA72Octets(int repetitions, string motif, HttpStatusCode attendu)
    {
        var mdp = string.Concat(Enumerable.Repeat(motif, repetitions));

        var reponse = await Creer(mdp: mdp);

        Assert.Equal(attendu, reponse.StatusCode);
        Assert.Equal(attendu == HttpStatusCode.Created ? 1 : 0, await NombreUtilisateurs());
    }

    [Theory]
    [InlineData("ab", HttpStatusCode.BadRequest)]                     // trop court
    [InlineData("abc", HttpStatusCode.Created)]                       // 3 : limite basse
    [InlineData("abcdefghijklmnopqrst", HttpStatusCode.Created)]      // 20 : limite haute
    [InlineData("abcdefghijklmnopqrstu", HttpStatusCode.BadRequest)]  // 21 : trop long
    [InlineData("léo", HttpStatusCode.BadRequest)]                    // accent
    [InlineData("leo martin", HttpStatusCode.BadRequest)]             // espace à l'intérieur
    [InlineData("leo@maison", HttpStatusCode.BadRequest)]             // caractère interdit
    [InlineData("Leo_2-B", HttpStatusCode.Created)]                   // majuscules normalisées, chiffres, - et _
    public async Task N11_Creer_FormatDuPseudo(string pseudo, HttpStatusCode attendu)
    {
        var reponse = await Creer(pseudo: pseudo);

        Assert.Equal(attendu, reponse.StatusCode);
        Assert.Equal(attendu == HttpStatusCode.Created ? 1 : 0, await NombreUtilisateurs());
    }
}
