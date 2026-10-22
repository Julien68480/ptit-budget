using Application.Interfaces;
using Domain;
using Domain.Entites;
using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Infrastructure.Seed;

/// <summary>
/// Jeu de données initial de production (FR403-985) : la famille de démonstration (Julien, Arya, Hanaé),
/// avec des tâches et des récompenses toutes Disponible, sans réalisation ni achat en attente.
/// Appelé au démarrage de l'API en environnement Production uniquement, et seulement si la base ne
/// contient encore aucun utilisateur : une prod en service n'est jamais modifiée.
/// Différences avec JeuDeDonneesDev : pas d'états de test (verrouillages, attentes), ids générés par
/// Mongo, et mots de passe OBLIGATOIRES (sinon personne ne pourrait se connecter à la prod).
/// </summary>
public static class JeuDeDonneesProd
{
    // Variables de .env.prod qui portent les mots de passe (valeurs jamais dans le dépôt, choisies par le parent).
    private const string VariableJulien = "MDP_PROD_JULIEN";
    private const string VariableArya = "MDP_PROD_ARYA";
    private const string VariableHanae = "MDP_PROD_HANAE";

    private const int SoldeDeDepart = 20;

    public static async Task InitialiserSiVide(MongoDbContext contexte, IHacheurMotDePasse hacheur, IConfiguration configuration)
    {
        // Déjà initialisée : on ne touche jamais à des données existantes.
        if (await contexte.Utilisateurs.CountDocumentsAsync(FilterDefinition<Utilisateur>.Empty) > 0)
        {
            return;
        }

        // Tous les mots de passe sont vérifiés AVANT la moindre insertion : en cas d'oubli,
        // la base reste vide (on pourra relancer une fois .env.prod corrigé).
        var mdpJulien = LireMotDePasse(configuration, VariableJulien);
        var mdpArya = LireMotDePasse(configuration, VariableArya);
        var mdpHanae = LireMotDePasse(configuration, VariableHanae);

        // Ids fabriqués ici : les tâches et récompenses Individuelles doivent référencer les enfants.
        var julien = new Parent { Id = NouvelId(), Pseudo = "julien", Prenom = "Julien", Nom = "Simon", Mdp = hacheur.Hacher(mdpJulien) };
        var arya = new Enfant { Id = NouvelId(), Pseudo = "arya", Prenom = "Arya", Nom = "Simon", Mdp = hacheur.Hacher(mdpArya), Solde = SoldeDeDepart };
        var hanae = new Enfant { Id = NouvelId(), Pseudo = "hanae", Prenom = "Hanaé", Nom = "Simon", Mdp = hacheur.Hacher(mdpHanae), Solde = SoldeDeDepart };

        // Utilisateurs en premier : « au moins un utilisateur » est le signal « déjà initialisée ».
        // Pas de transaction (pas de replica set) : si l'insertion est interrompue ensuite (base tombée),
        // les comptes existent mais il manque des tâches ou récompenses ; on ne recommence pas tout seul,
        // car on recréerait des doublons. Correctif : vider la base de prod et redémarrer l'API.
        await contexte.Utilisateurs.InsertManyAsync(new Utilisateur[] { julien, arya, hanae });

        await contexte.Taches.InsertManyAsync(new[]
        {
            // Individuelles d'Arya
            Tache("Ranger sa chambre", "Lit fait, jouets rangés, linge au panier", TypeTache.Individuelle, arya.Id, 10, max: 1),
            Tache("Faire ses devoirs", "Devoirs du jour terminés et cartable prêt", TypeTache.Individuelle, arya.Id, 10, max: 1),
            Tache("Nourrir le chat", "Croquettes et eau fraîche, matin et soir", TypeTache.Individuelle, arya.Id, 5, max: 2),
            // Individuelles d'Hanaé
            Tache("Faire son lit", "Couette tirée et oreiller en place", TypeTache.Individuelle, hanae.Id, 5, max: 1),
            Tache("Ranger ses jouets", "Tous les jouets dans leurs bacs", TypeTache.Individuelle, hanae.Id, 5, max: 2),
            Tache("Arroser les plantes", "Plantes du salon et du balcon", TypeTache.Individuelle, hanae.Id, 10, max: 2,
                frequence: FrequenceReinitialisationTache.Hebdomadaire),
            // Communes : compteur partagé entre les deux enfants
            Tache("Mettre la table", "Assiettes, couverts et verres pour toute la famille", TypeTache.Commune, null, 5, max: 2),
            Tache("Débarrasser la table", "Tout ramener à la cuisine et essuyer la table", TypeTache.Commune, null, 5, max: 2),
            Tache("Vider le lave-vaisselle", "Ranger la vaisselle propre à sa place", TypeTache.Commune, null, 10, max: 1),
            Tache("Sortir les poubelles", "Poubelles et tri sélectif jusqu'au container", TypeTache.Commune, null, 5, max: 1),
            Tache("Laver la voiture", "Avec un parent : carrosserie et intérieur", TypeTache.Commune, null, 20, max: 1,
                frequence: FrequenceReinitialisationTache.Hebdomadaire),
        });

        await contexte.Recompenses.InsertManyAsync(new[]
        {
            // Communes : prix et stock partagés, l'achat par un enfant impacte l'autre
            Commune("Soirée cinéma", prixMin: 30, prixActuel: 40, prixMax: 60, stock: 2, FrequenceReinitialisationStock.Mensuelle),
            Commune("Pizza du vendredi", prixMin: 20, prixActuel: 30, prixMax: 50, stock: 1, FrequenceReinitialisationStock.Hebdomadaire),
            Commune("Sortie piscine", prixMin: 50, prixActuel: 60, prixMax: 100, stock: 1, FrequenceReinitialisationStock.Mensuelle),
            // Individuelles pour les deux enfants : chacun a son prix et son stock
            Individuelle("30 min de tablette", prixMin: 10, prixActuel: 20, prixMax: 40, stock: 3, FrequenceReinitialisationStock.Hebdomadaire, arya.Id, hanae.Id),
            Individuelle("Choisir le dessert", prixMin: 10, prixActuel: 15, prixMax: 30, stock: 2, FrequenceReinitialisationStock.Hebdomadaire, arya.Id, hanae.Id),
            Individuelle("Se coucher 30 min plus tard", prixMin: 15, prixActuel: 25, prixMax: 40, stock: 1, FrequenceReinitialisationStock.Hebdomadaire, arya.Id, hanae.Id),
            // Individuelles réservées à un seul enfant : invisibles pour l'autre
            Individuelle("Livre au choix", prixMin: 40, prixActuel: 50, prixMax: 80, stock: 1, FrequenceReinitialisationStock.Mensuelle, arya.Id),
            Individuelle("Planche d'autocollants", prixMin: 5, prixActuel: 10, prixMax: 20, stock: 2, FrequenceReinitialisationStock.Hebdomadaire, hanae.Id),
        });
    }

    // Mot de passe obligatoire et conforme à la règle de POST /enfant (8 caractères, 72 octets).
    // Le message nomme la variable, jamais sa valeur : il finit dans les logs du conteneur.
    private static string LireMotDePasse(IConfiguration configuration, string variable)
    {
        var motDePasse = configuration[variable];
        if (string.IsNullOrWhiteSpace(motDePasse) || !Utilisateur.MotDePasseEstValide(motDePasse))
        {
            throw new InvalidOperationException(
                $"{variable} absente de .env.prod ou invalide (8 caractères minimum, 72 octets maximum) : " +
                "jeu de données de production non créé, base laissée vide.");
        }
        return motDePasse;
    }

    // Les sous-documents et les ids référencés ne sont pas générés par le driver (voir MongoMapping).
    private static string NouvelId() => ObjectId.GenerateNewId().ToString();

    private static Tache Tache(string titre, string description, TypeTache type, string? enfantId, int valeurBase, int max,
        FrequenceReinitialisationTache frequence = FrequenceReinitialisationTache.Quotidienne) => new()
    {
        Titre = titre,
        Description = description,
        TypeTache = type,
        EnfantId = enfantId,
        ValeurBase = valeurBase,
        FrequenceReinitialisation = frequence,
        ExecutionMax = max,
        ExecutionFaite = 0,
        Statut = StatutTache.Disponible,
        UpdatedAt = DateTime.UtcNow,
    };

    // Taux et délai identiques pour toutes les récompenses : valeurs du modèle économique encore à définir (CLAUDE.md, section 9).
    private static Recompense Base(string titre, TypeRecompense type, int prixMin, int prixMax, int stock,
        FrequenceReinitialisationStock frequence) => new()
    {
        Titre = titre,
        TypeRecompense = type,
        PrixMin = prixMin,
        PrixMax = prixMax,
        TauxAugmentation = 5,
        TauxDiminution = 2,
        DelaiInactiviteJours = 7,
        FrequenceReinitialisationStock = frequence,
        StockMax = stock,
        UpdatedAt = DateTime.UtcNow,
    };

    private static Recompense Commune(string titre, int prixMin, int prixActuel, int prixMax, int stock,
        FrequenceReinitialisationStock frequence)
    {
        var recompense = Base(titre, TypeRecompense.Commune, prixMin, prixMax, stock, frequence);
        recompense.PrixActuel = prixActuel;
        recompense.Stock = stock;
        recompense.Statut = StatutRecompense.Disponible;
        return recompense;
    }

    private static Recompense Individuelle(string titre, int prixMin, int prixActuel, int prixMax, int stock,
        FrequenceReinitialisationStock frequence, params string[] enfantIds)
    {
        var recompense = Base(titre, TypeRecompense.Individuelle, prixMin, prixMax, stock, frequence);
        recompense.ParEnfant = enfantIds
            .Select(id => new EtatRecompenseEnfant { EnfantId = id, PrixActuel = prixActuel, Stock = stock, Statut = StatutRecompense.Disponible })
            .ToList();
        return recompense;
    }
}
