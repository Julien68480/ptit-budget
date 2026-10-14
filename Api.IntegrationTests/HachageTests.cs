using Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests;

/// <summary>
/// Tests du hachage des mots de passe (étape 9). On teste le service réellement enregistré
/// dans l'API, donc aussi son branchement. Pas besoin de MongoDB : on n'hérite pas de
/// TestIntegration (dont le nettoyage a besoin de la base).
/// Les identifiants H-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
/// </summary>
public class HachageTests : IClassFixture<FabriqueApi>
{
    private readonly IHacheurMotDePasse _hacheur;

    public HachageTests(FabriqueApi fabrique)
    {
        // On demande le service au conteneur d'injection de l'API, comme le ferait un controller
        _hacheur = fabrique.Services.GetRequiredService<IHacheurMotDePasse>();
    }

    [Fact]
    public void H01_Hacher_NeContientPasLeMotDePasseEnClair()
    {
        var hash = _hacheur.Hacher("chat123");

        Assert.False(string.IsNullOrWhiteSpace(hash));
        Assert.DoesNotContain("chat123", hash);
    }

    [Fact]
    public void H02_Hacher_DeuxFoisLeMemeMotDePasse_DonneDeuxHashDifferents()
    {
        // Preuve du sel : sans lui, Léa et Tom avec le même mot de passe auraient la même empreinte
        var hash1 = _hacheur.Hacher("chat123");
        var hash2 = _hacheur.Hacher("chat123");

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void H03_Verifier_BonMotDePasse_RenvoieVrai()
    {
        var hash = _hacheur.Hacher("chat123");

        Assert.True(_hacheur.Verifier(hash, "chat123"));
    }

    [Theory]
    [InlineData("chat124")]   // un caractère de différence
    [InlineData("Chat123")]   // une majuscule : le mot de passe est sensible à la casse
    [InlineData("")]          // vide
    public void H04_Verifier_MauvaisMotDePasse_RenvoieFaux(string essai)
    {
        var hash = _hacheur.Hacher("chat123");

        Assert.False(_hacheur.Verifier(hash, essai));
    }

    [Theory]
    [InlineData("")]              // compte du jeu de dev sans mot de passe
    [InlineData("pas-un-hash")]   // valeur corrompue ou écrite à la main en base
    public void H05_Verifier_EmpreinteInvalide_RenvoieFauxSansException(string empreinte)
    {
        // bcrypt lève une exception sur une empreinte illisible : le port promet « faux », jamais d'exception
        Assert.False(_hacheur.Verifier(empreinte, "chat123"));
    }
}
