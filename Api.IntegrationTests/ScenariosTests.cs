using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain;

namespace Api.IntegrationTests;

/// <summary>
/// Tests de scénario : un seul test enchaîne tout le parcours d'une US, dans l'ordre réel
/// d'utilisation. Complète les tests par route (un critère = un test indépendant) en prouvant
/// que les routes fonctionnent ensemble.
/// </summary>
public class ScenariosTests : TestIntegration
{
    public ScenariosTests(FabriqueApi fabrique) : base(fabrique) { }

    [Fact]
    public async Task S01_ParcoursUS1_DeclarerValiderRefuser()
    {
        // ===== Arrange : Léa (solde 100), « Débarrasser la table » (valeur 10, 2 fois par jour)
        var lea = await InsererEnfant("Léa", solde: 100);
        var tache = await InsererTache(TypeTache.Individuelle, lea.Id,
            executionMax: 2, titre: "Débarrasser la table", valeurBase: 10);
        var clientLea = ClientEnfant(lea.Id);

        // ===== 1. Léa voit sa tâche, disponible, 0/2
        var taches = await LireListe(await clientLea.GetAsync("/tache"));
        var vue = Assert.Single(taches);
        Assert.Equal("Disponible", vue.GetProperty("statut").GetString());
        Assert.Equal(0, vue.GetProperty("executionFaite").GetInt32());

        // ===== 2. Léa débarrasse deux fois, sans attendre son parent : la 2e verrouille la tâche
        var premiere = await clientLea.PostAsync($"/tache/{tache.Id}/declarer", null);
        Assert.Equal(HttpStatusCode.OK, premiere.StatusCode);
        var idPremiere = (await premiere.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

        var deuxieme = await clientLea.PostAsync($"/tache/{tache.Id}/declarer", null);
        Assert.Equal(HttpStatusCode.OK, deuxieme.StatusCode);
        var idDeuxieme = (await deuxieme.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

        vue = Assert.Single(await LireListe(await clientLea.GetAsync("/tache")));
        Assert.Equal("Verrouillee", vue.GetProperty("statut").GetString());
        Assert.Equal(2, vue.GetProperty("executionFaite").GetInt32());

        // ===== 3. Une 3e déclaration est refusée : limite atteinte
        var troisieme = await clientLea.PostAsync($"/tache/{tache.Id}/declarer", null);
        await AssertErreur(troisieme, (HttpStatusCode)422, "Limite déjà atteinte");

        // ===== 4. Le parent voit les 2 déclarations de Léa en attente, la plus ancienne en premier
        var enAttente = await LireListe(await ClientParent.GetAsync("/realisation/en-attente"));
        Assert.Equal(new[] { idPremiere, idDeuxieme }, enAttente.Select(r => r.GetProperty("id").GetString()));
        Assert.All(enAttente, r => Assert.Equal("Léa", r.GetProperty("enfant").GetProperty("prenom").GetString()));

        // ===== 5. Le parent valide la 1re avec un bonus de 5 : solde 100 + 10 + 5 = 115
        var validation = await ClientParent.PostAsJsonAsync($"/realisation/{idPremiere}/valider", new { bonus = 5 });
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        Assert.Equal(115, (await validation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("soldeEnfant").GetInt32());

        // ===== 6. Le parent refuse la 2e : la tâche redevient disponible pour Léa (1/2)
        var refus = await ClientParent.PostAsync($"/realisation/{idDeuxieme}/refuser", null);
        Assert.Equal(HttpStatusCode.OK, refus.StatusCode);

        vue = Assert.Single(await LireListe(await clientLea.GetAsync("/tache")));
        Assert.Equal("Disponible", vue.GetProperty("statut").GetString());
        Assert.Equal(1, vue.GetProperty("executionFaite").GetInt32());

        // ===== 7. Plus rien n'attend le parent
        Assert.Empty(await LireListe(await ClientParent.GetAsync("/realisation/en-attente")));

        // ===== Assert final : l'état de la base raconte tout le parcours
        Assert.Equal(115, (await RelireEnfant(lea.Id)).Solde);
        var tacheFinale = await RelireTache(tache.Id);
        Assert.Equal(1, tacheFinale.ExecutionFaite);
        Assert.Equal(StatutTache.Disponible, tacheFinale.Statut);
        var validee = tacheFinale.Realisations.Single(r => r.Id == idPremiere);
        Assert.Equal(StatutRealisation.Validee, validee.Statut);
        Assert.Equal(15, validee.GainTotal);
        Assert.Equal(StatutRealisation.Refusee, tacheFinale.Realisations.Single(r => r.Id == idDeuxieme).Statut);
    }

    [Fact]
    public async Task S02_ParcoursUS2_AcheterValiderRefuser()
    {
        // ===== Arrange : Léa et Tom (100 points chacun), « Soirée cinéma » (Commune, 40, hausse 5, max 60, stock 2)
        var lea = await InsererEnfant("Léa", solde: 100);
        var tom = await InsererEnfant("Tom", solde: 100);
        var cinema = new Domain.Entites.Recompense
        {
            Titre = "Soirée cinéma", TypeRecompense = TypeRecompense.Commune,
            PrixMin = 30, PrixMax = 60, TauxAugmentation = 5,
            PrixActuel = 40, Stock = 2, Statut = StatutRecompense.Disponible,
        };
        await Contexte.Recompenses.InsertOneAsync(cinema);
        var clientLea = ClientEnfant(lea.Id);
        var clientTom = ClientEnfant(tom.Id);

        // ===== 1. Léa voit la récompense, disponible, 40 points, stock 2
        var vue = Assert.Single(await LireListe(await clientLea.GetAsync("/recompense")));
        Assert.Equal("Disponible", vue.GetProperty("statut").GetString());
        Assert.Equal(40, vue.GetProperty("prixActuel").GetInt32());
        Assert.Equal(2, vue.GetProperty("stock").GetInt32());

        // ===== 2. Léa l'achète : débitée de 40, stock 1
        var achatLea = await clientLea.PostAsync($"/recompense/{cinema.Id}/acheter", null);
        Assert.Equal(HttpStatusCode.OK, achatLea.StatusCode);
        var corpsLea = await achatLea.Content.ReadFromJsonAsync<JsonElement>();
        var idAchatLea = corpsLea.GetProperty("id").GetString();
        Assert.Equal(40, corpsLea.GetProperty("prixPaye").GetInt32());
        Assert.Equal(60, corpsLea.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(1, corpsLea.GetProperty("stockRestant").GetInt32());

        // ===== 3. Tom la voit verrouillée ; s'il tente quand même : 409, et son solde est intact (remboursé)
        vue = Assert.Single(await LireListe(await clientTom.GetAsync("/recompense")));
        Assert.Equal("Verrouillee", vue.GetProperty("statut").GetString());
        var tentativeTom = await clientTom.PostAsync($"/recompense/{cinema.Id}/acheter", null);
        await AssertErreur(tentativeTom, HttpStatusCode.Conflict,
            "Cette récompense est déjà en cours d'achat par un autre enfant, réessayez plus tard.");
        Assert.Equal(100, (await RelireEnfant(tom.Id)).Solde);

        // ===== 4. Le parent voit uniquement l'achat de Léa en attente
        var enAttente = Assert.Single(await LireListe(await ClientParent.GetAsync("/achat/en-attente")));
        Assert.Equal(idAchatLea, enAttente.GetProperty("id").GetString());
        Assert.Equal("Léa", enAttente.GetProperty("enfant").GetProperty("prenom").GetString());

        // ===== 5. Le parent valide la délivrance : le prix monte à 45
        var validation = await ClientParent.PostAsync($"/achat/{idAchatLea}/valider", null);
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        Assert.Equal(45, (await validation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nouveauPrix").GetInt32());

        // ===== 6. Tom l'achète à son tour, au nouveau prix : 45, stock 0
        var achatTom = await clientTom.PostAsync($"/recompense/{cinema.Id}/acheter", null);
        Assert.Equal(HttpStatusCode.OK, achatTom.StatusCode);
        var corpsTom = await achatTom.Content.ReadFromJsonAsync<JsonElement>();
        var idAchatTom = corpsTom.GetProperty("id").GetString();
        Assert.Equal(45, corpsTom.GetProperty("prixPaye").GetInt32());
        Assert.Equal(55, corpsTom.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(0, corpsTom.GetProperty("stockRestant").GetInt32());

        // ===== 7. Le parent refuse la délivrance à Tom : remboursé de 45, stock 1
        var refus = await ClientParent.PostAsync($"/achat/{idAchatTom}/refuser", null);
        Assert.Equal(HttpStatusCode.OK, refus.StatusCode);
        var corpsRefus = await refus.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(100, corpsRefus.GetProperty("soldeEnfant").GetInt32());
        Assert.Equal(1, corpsRefus.GetProperty("stockRestant").GetInt32());

        // ===== 8. Léa revoit la récompense : 45 (pas de hausse après un refus), stock 1, disponible
        vue = Assert.Single(await LireListe(await clientLea.GetAsync("/recompense")));
        Assert.Equal(45, vue.GetProperty("prixActuel").GetInt32());
        Assert.Equal(1, vue.GetProperty("stock").GetInt32());
        Assert.Equal("Disponible", vue.GetProperty("statut").GetString());

        // ===== 9. Plus rien n'attend le parent
        Assert.Empty(await LireListe(await ClientParent.GetAsync("/achat/en-attente")));

        // ===== Assert final : l'état de la base raconte tout le parcours
        var finale = await RelireRecompense(cinema.Id);
        Assert.Equal(45, finale.PrixActuel);
        Assert.Equal(1, finale.Stock);
        Assert.Equal(StatutRecompense.Disponible, finale.Statut);
        Assert.Equal(2, finale.Achats.Count);   // la tentative refusée de Tom (étape 3) n'a créé aucun achat
        var achatFinalLea = finale.Achats.Single(a => a.Id == idAchatLea);
        Assert.Equal(StatutAchat.Validee, achatFinalLea.Statut);
        Assert.Equal(40, achatFinalLea.PrixPaye);
        var achatFinalTom = finale.Achats.Single(a => a.Id == idAchatTom);
        Assert.Equal(StatutAchat.Refusee, achatFinalTom.Statut);
        Assert.Equal(45, achatFinalTom.PrixPaye);
        Assert.Equal(60, (await RelireEnfant(lea.Id)).Solde);
        Assert.Equal(100, (await RelireEnfant(tom.Id)).Solde);
    }

    private static async Task<List<JsonElement>> LireListe(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var liste = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(liste);
        return liste;
    }
}
