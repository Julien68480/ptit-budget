using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Domain;
using Domain.Entites;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration de POST /auth/login (étape 9) : réponse du contrat (page 5)
/// et vrai JWT signé. Les identifiants C-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class ConnexionTests : TestIntegration
{
    private const string MessageRefus = "Pseudo ou mot de passe incorrect";

    public ConnexionTests(FabriqueApi fabrique) : base(fabrique) { }

    private Task<HttpResponseMessage> SeConnecter(string pseudo, string mdp)
        => Client.PostAsJsonAsync("/auth/login", new { pseudo, mdp });

    [Fact]
    public async Task C01_Login_EnfantBonsIdentifiants_RenvoieExactementLeContrat()
    {
        // Arrange
        var arya = await InsererUtilisateur(Role.Enfant, "arya", "chat123");

        // Act
        var reponse = await SeConnecter("arya", "chat123");

        // Assert : exactement les 4 champs de la page 5, aucun champ en trop (ni mdp, ni hash)
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        var champs = corps.EnumerateObject().Select(c => c.Name).OrderBy(n => n);
        Assert.Equal(new[] { "expiresIn", "id", "role", "token" }, champs);
        Assert.False(string.IsNullOrWhiteSpace(corps.GetProperty("token").GetString()));
        Assert.Equal(3600, corps.GetProperty("expiresIn").GetInt32());
        Assert.Equal("Enfant", corps.GetProperty("role").GetString());
        Assert.Equal(arya.Id, corps.GetProperty("id").GetString());
    }

    [Fact]
    public async Task C02_Login_ParentBonsIdentifiants_RenvoieRoleParent()
    {
        // Arrange
        var julien = await InsererUtilisateur(Role.Parent, "julien", "papa456");

        // Act
        var reponse = await SeConnecter("julien", "papa456");

        // Assert : le rôle vient de la base
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Parent", corps.GetProperty("role").GetString());
        Assert.Equal(julien.Id, corps.GetProperty("id").GetString());
    }

    [Fact]
    public async Task C03_Login_TokenEstUnJwtSigneAvecIdRoleEtExpiration()
    {
        // Arrange
        var arya = await InsererUtilisateur(Role.Enfant, "arya", "chat123");
        var avant = DateTime.UtcNow;

        // Act
        var reponse = await SeConnecter("arya", "chat123");
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        var token = corps.GetProperty("token").GetString();

        // Assert : signature, émetteur, audience et expiration vérifiés avec les réglages de la fabrique
        var resultat = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = FabriqueApi.JwtEmetteur,
            ValidAudience = FabriqueApi.JwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(FabriqueApi.JwtCle)),
            ClockSkew = TimeSpan.Zero,
        });
        Assert.True(resultat.IsValid, resultat.Exception?.Message);

        // Assert contenu : qui (sub), quel rôle, jusqu'à quand (60 min), et algorithme attendu
        var jwt = (JsonWebToken)resultat.SecurityToken;
        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal(arya.Id, jwt.Subject);
        Assert.Equal("Enfant", jwt.GetClaim("role").Value);
        // exp est arrondi à la seconde : marge d'une seconde de chaque côté
        Assert.InRange(jwt.ValidTo, avant.AddMinutes(60).AddSeconds(-1), DateTime.UtcNow.AddMinutes(60).AddSeconds(1));
    }

    [Theory]
    [InlineData("arya", "mauvais")]     // mot de passe faux
    [InlineData("inconnu", "chat123")]  // pseudo inconnu
    public async Task C04_Login_IdentifiantsIncorrects_Renvoie401MessageIdentique(string pseudo, string mdp)
    {
        // Arrange
        await InsererUtilisateur(Role.Enfant, "arya", "chat123");

        // Act
        var reponse = await SeConnecter(pseudo, mdp);

        // Assert : même code et même message dans les deux cas, pour ne pas révéler quels pseudos existent
        await AssertErreur(reponse, HttpStatusCode.Unauthorized, MessageRefus);
    }

    [Theory]
    [InlineData("")]             // compte du jeu de dev sans mot de passe
    [InlineData("pas-un-hash")]  // valeur corrompue en base
    public async Task C05_Login_CompteSansEmpreinteValide_Renvoie401EtNon500(string mdpEnBase)
    {
        // Arrange : écrit directement en base, sans passer par le hacheur
        await Contexte.Utilisateurs.InsertOneAsync(new Enfant { Pseudo = "arya", Mdp = mdpEnBase, Nom = "Test", Prenom = "Arya" });

        // Act : un mot de passe quelconque est saisi (un mot de passe vide serait refusé avant, en 400)
        var reponse = await SeConnecter("arya", "chat123");

        // Assert : un compte sans vrai mot de passe ne permet jamais de se connecter, ni ne fait planter l'API
        await AssertErreur(reponse, HttpStatusCode.Unauthorized, MessageRefus);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"pseudo\":\"arya\"}")]
    [InlineData("{\"mdp\":\"chat123\"}")]
    [InlineData("{\"pseudo\":\"\",\"mdp\":\"chat123\"}")]
    [InlineData("{\"pseudo\":\"arya\",\"mdp\":\"\"}")]
    public async Task C06_Login_BodyInvalide_Renvoie400(string body)
    {
        // Arrange : un compte valide existe, pour prouver que c'est bien le body qui est refusé
        await InsererUtilisateur(Role.Enfant, "arya", "chat123");

        // Act
        var reponse = await Client.PostAsync("/auth/login", new StringContent(body, Encoding.UTF8, "application/json"));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal("application/problem+json", reponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task C07_Login_PseudoAvecMajusculesEtEspaces_EstNormalise()
    {
        // Arrange : les pseudos sont stockés normalisés (minuscules, sans espaces autour)
        var arya = await InsererUtilisateur(Role.Enfant, "arya", "chat123");

        // Act
        var reponse = await SeConnecter("  Arya ", "chat123");

        // Assert : le pseudo est normalisé, le mot de passe jamais (il reste sensible à la casse, voir H-04)
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(arya.Id, corps.GetProperty("id").GetString());
    }
}
