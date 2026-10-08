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
        var enAttente = await LireListe(await Client.GetAsync("/realisation/en-attente"));
        Assert.Equal(new[] { idPremiere, idDeuxieme }, enAttente.Select(r => r.GetProperty("id").GetString()));
        Assert.All(enAttente, r => Assert.Equal("Léa", r.GetProperty("enfant").GetProperty("prenom").GetString()));

        // ===== 5. Le parent valide la 1re avec un bonus de 5 : solde 100 + 10 + 5 = 115
        var validation = await Client.PostAsJsonAsync($"/realisation/{idPremiere}/valider", new { bonus = 5 });
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        Assert.Equal(115, (await validation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("soldeEnfant").GetInt32());

        // ===== 6. Le parent refuse la 2e : la tâche redevient disponible pour Léa (1/2)
        var refus = await Client.PostAsync($"/realisation/{idDeuxieme}/refuser", null);
        Assert.Equal(HttpStatusCode.OK, refus.StatusCode);

        vue = Assert.Single(await LireListe(await clientLea.GetAsync("/tache")));
        Assert.Equal("Disponible", vue.GetProperty("statut").GetString());
        Assert.Equal(1, vue.GetProperty("executionFaite").GetInt32());

        // ===== 7. Plus rien n'attend le parent
        Assert.Empty(await LireListe(await Client.GetAsync("/realisation/en-attente")));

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

    private static async Task<List<JsonElement>> LireListe(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var liste = await reponse.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(liste);
        return liste;
    }
}
