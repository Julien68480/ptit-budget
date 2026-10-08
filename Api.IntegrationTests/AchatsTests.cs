using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;
using Domain.Entites;
using MongoDB.Driver;

namespace Api.IntegrationTests;

/// <summary>
/// Tests d'intégration des routes de AchatsController (US2, côté parent).
/// Les identifiants E-xx renvoient aux scénarios de la page Confluence « 8 - Tests ».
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
        var reponse = await Client.GetAsync("/achat/en-attente");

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
        var reponse = await Client.GetAsync("/achat/en-attente");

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
        var reponse = await Client.GetAsync("/achat/en-attente");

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
        var reponse = await Client.GetAsync("/achat/en-attente");

        // Assert : le plus ancien en premier, quel que soit l'ordre en base
        var achats = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(achats);
        Assert.Equal(new[] { ilYa3Jours.Id, ilYa2Jours.Id, ilYa1Jour.Id },
            achats.Select(a => a.GetProperty("id").GetString()));
    }
}
