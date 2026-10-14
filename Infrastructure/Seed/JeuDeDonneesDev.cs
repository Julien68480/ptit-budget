using Application.Interfaces;
using Domain;
using Domain.Entites;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace Infrastructure.Seed;

/// <summary>
/// Jeu de données de développement (FR403-787) : une famille (Julien, Arya, Hanaé) et des tâches
/// et des récompenses couvrant les scénarios de l'US1 et de l'US2, pour les tests manuels dans Swagger.
/// Appelé au démarrage de l'API en environnement Development uniquement (jamais en Testing ni en prod),
/// et seulement si la base ne contient encore aucun utilisateur.
/// Ids fixes et lisibles : identiques à chaque initialisation, ils peuvent être notés dans la page 8.
/// </summary>
public static class JeuDeDonneesDev
{
    // Utilisateurs (…a = enfants, …b = parent)
    public const string IdArya = "6700000000000000000000a1";
    public const string IdHanae = "6700000000000000000000a2";
    public const string IdJulien = "6700000000000000000000b1";

    // Tâches (…c)
    public const string IdRangerChambre = "6700000000000000000000c1";
    public const string IdDebarrasserTable = "6700000000000000000000c2";
    public const string IdNourrirChat = "6700000000000000000000c3";
    public const string IdMettreTable = "6700000000000000000000c4";
    public const string IdFaireLit = "6700000000000000000000c5";
    public const string IdTondrePelouse = "6700000000000000000000c6";
    public const string IdArroserPlantes = "6700000000000000000000c7";
    public const string IdSortirPoubelles = "6700000000000000000000c8";

    // Réalisations déjà présentes (…d)
    public const string IdRealisationFaireLitValidee = "6700000000000000000000d1";
    public const string IdRealisationArroserEnAttente = "6700000000000000000000d2";
    public const string IdRealisationPoubellesEnAttente = "6700000000000000000000d3";

    // Récompenses (…e)
    public const string IdSoireeCinema = "6700000000000000000000e1";
    public const string IdTablette = "6700000000000000000000e2";
    public const string IdBonbons = "6700000000000000000000e3";
    public const string IdSortiePiscine = "6700000000000000000000e4";

    // Achats déjà présents (…f)
    public const string IdAchatBonbonsEnAttente = "6700000000000000000000f1";

    public static async Task InitialiserSiVide(MongoDbContext contexte)
    {
        // Déjà initialisée : on ne touche jamais à des données existantes.
        if (await contexte.Utilisateurs.CountDocumentsAsync(FilterDefinition<Utilisateur>.Empty) > 0)
        {
            return;
        }

        // Mdp vide ici : renseigné ensuite par CompleterMotsDePasse, à partir de .env.dev.
        // Jamais de mot de passe en clair en base, ni dans le code.
        await contexte.Utilisateurs.InsertManyAsync(new Utilisateur[]
        {
            new Parent { Id = IdJulien, Pseudo = "julien", Prenom = "Julien", Nom = "Simon" },
            new Enfant { Id = IdArya, Pseudo = "arya", Prenom = "Arya", Nom = "Simon", Solde = 50 },
            new Enfant { Id = IdHanae, Pseudo = "hanae", Prenom = "Hanaé", Nom = "Simon", Solde = 30 },
        });

        var maintenant = DateTime.UtcNow;

        await contexte.Taches.InsertManyAsync(new[]
        {
            // Déclaration nominale (D-01), verrouillage à 1/1
            Tache(IdRangerChambre, "Ranger sa chambre", TypeTache.Individuelle, IdArya, 10, max: 1),
            // Déclarer 2 fois sans attendre le parent (D-02)
            Tache(IdDebarrasserTable, "Débarrasser la table", TypeTache.Individuelle, IdArya, 5, max: 2),
            // Invisible pour Arya (G-02), 404 si elle la déclare (D-05)
            Tache(IdNourrirChat, "Nourrir le chat", TypeTache.Individuelle, IdHanae, 10, max: 1),
            // Commune partagée (D-03), puis 409 pour l'autre enfant (D-07)
            Tache(IdMettreTable, "Mettre la table", TypeTache.Commune, null, 5, max: 1),
            // Limite atteinte (D-06), réalisation déjà validée : 409 si on la revalide (V-06 / F-06)
            Tache(IdFaireLit, "Faire son lit", TypeTache.Individuelle, IdArya, 10, max: 1, faite: 1,
                statut: StatutTache.Verrouillee,
                new Realisation { Id = IdRealisationFaireLitValidee, EnfantId = IdArya, DateDeclaration = maintenant.AddDays(-1),
                                  Statut = StatutRealisation.Validee, GainTotal = 10 }),
            // Hors saison (D-08)
            Tache(IdTondrePelouse, "Tondre la pelouse", TypeTache.Commune, null, 20, max: 1,
                statut: StatutTache.Desactivee),
            // En attente : le parent la voit (R-xx) et la valide, avec ou sans bonus (V-01, V-02)
            Tache(IdArroserPlantes, "Arroser les plantes", TypeTache.Individuelle, IdHanae, 10, max: 2, faite: 1,
                statut: StatutTache.Disponible,
                new Realisation { Id = IdRealisationArroserEnAttente, EnfantId = IdHanae, DateDeclaration = maintenant.AddHours(-3),
                                  Statut = StatutRealisation.DeclareeFaite }),
            // En attente sur une Commune verrouillée : le parent la refuse, la tâche redevient Disponible (F-01)
            Tache(IdSortirPoubelles, "Sortir les poubelles", TypeTache.Commune, null, 5, max: 1, faite: 1,
                statut: StatutTache.Verrouillee,
                new Realisation { Id = IdRealisationPoubellesEnAttente, EnfantId = IdArya, DateDeclaration = maintenant.AddHours(-1),
                                  Statut = StatutRealisation.DeclareeFaite }),
        });

        await contexte.Recompenses.InsertManyAsync(new[]
        {
            // Commune disponible : visible par les deux enfants, prix et stock partagés
            new Recompense
            {
                Id = IdSoireeCinema, Titre = "Soirée cinéma", TypeRecompense = TypeRecompense.Commune,
                PrixMin = 30, PrixMax = 60, TauxAugmentation = 5, TauxDiminution = 5, DelaiInactiviteJours = 7,
                FrequenceReinitialisationStock = FrequenceReinitialisationStock.Mensuelle, StockMax = 2,
                PrixActuel = 40, Stock = 2, Statut = StatutRecompense.Disponible, UpdatedAt = maintenant,
            },
            // Individuelle pour les deux enfants : chacun voit SON prix et SON stock (L-04)
            new Recompense
            {
                Id = IdTablette, Titre = "30 min de tablette", TypeRecompense = TypeRecompense.Individuelle,
                PrixMin = 10, PrixMax = 40, TauxAugmentation = 5, TauxDiminution = 2, DelaiInactiviteJours = 3,
                FrequenceReinitialisationStock = FrequenceReinitialisationStock.Hebdomadaire, StockMax = 3,
                ParEnfant = new List<EtatRecompenseEnfant>
                {
                    new() { EnfantId = IdArya, PrixActuel = 20, Stock = 3, Statut = StatutRecompense.Disponible },
                    new() { EnfantId = IdHanae, PrixActuel = 25, Stock = 1, Statut = StatutRecompense.Disponible },
                },
                UpdatedAt = maintenant,
            },
            // Individuelle d'Arya seulement : invisible pour Hanaé (L-02).
            // Arya l'a déjà achetée (10 points, déjà débités de son solde) : achat en attente de
            // délivrance, visible dans GET /achat/en-attente ; son entrée est verrouillée (409 si elle la rachète).
            new Recompense
            {
                Id = IdBonbons, Titre = "Bonbons", TypeRecompense = TypeRecompense.Individuelle,
                PrixMin = 5, PrixMax = 20, TauxAugmentation = 2, TauxDiminution = 1, DelaiInactiviteJours = 7,
                FrequenceReinitialisationStock = FrequenceReinitialisationStock.Hebdomadaire, StockMax = 2,
                ParEnfant = new List<EtatRecompenseEnfant>
                {
                    new() { EnfantId = IdArya, PrixActuel = 10, Stock = 1, Statut = StatutRecompense.Verrouillee },
                },
                Achats = new List<Achat>
                {
                    new() { Id = IdAchatBonbonsEnAttente, EnfantId = IdArya, DateAchat = maintenant.AddHours(-2),
                            PrixPaye = 10, Statut = StatutAchat.EnAttenteDeValidation },
                },
                UpdatedAt = maintenant,
            },
            // Commune hors saison : listée, mais l'appli la grise (L-02)
            new Recompense
            {
                Id = IdSortiePiscine, Titre = "Sortie piscine", TypeRecompense = TypeRecompense.Commune,
                PrixMin = 50, PrixMax = 100, TauxAugmentation = 10, TauxDiminution = 5, DelaiInactiviteJours = 14,
                FrequenceReinitialisationStock = FrequenceReinitialisationStock.Mensuelle, StockMax = 1,
                PrixActuel = 60, Stock = 1, Statut = StatutRecompense.Desactivee, UpdatedAt = maintenant,
            },
        });
    }

    // Variable de .env.dev qui porte le mot de passe de chaque compte de dev (valeur jamais dans le dépôt).
    private static readonly (string Id, string Variable)[] MotsDePasseDev =
    {
        (IdJulien, "MDP_DEV_JULIEN"),
        (IdArya, "MDP_DEV_ARYA"),
        (IdHanae, "MDP_DEV_HANAE"),
    };

    // Donne un mot de passe (haché) aux comptes de dev qui n'en ont pas encore, à partir de .env.dev.
    // Un mot de passe déjà défini n'est jamais écrasé. Renvoie les variables absentes, pour avertir.
    public static async Task<IReadOnlyList<string>> CompleterMotsDePasse(
        MongoDbContext contexte, IHacheurMotDePasse hacheur, IConfiguration configuration)
    {
        var manquantes = new List<string>();
        foreach (var (id, variable) in MotsDePasseDev)
        {
            var motDePasse = configuration[variable];
            if (string.IsNullOrWhiteSpace(motDePasse))
            {
                manquantes.Add(variable);
                continue;
            }

            // Filtre « encore sans mot de passe » : ne touche jamais un mot de passe existant
            await contexte.Utilisateurs.UpdateOneAsync(
                u => u.Id == id && u.Mdp == "",
                Builders<Utilisateur>.Update.Set(u => u.Mdp, hacheur.Hacher(motDePasse)));
        }
        return manquantes;
    }

    private static Tache Tache(string id, string titre, TypeTache type, string? enfantId, int valeurBase,
        int max, int faite = 0, StatutTache statut = StatutTache.Disponible, params Realisation[] realisations) => new()
    {
        Id = id,
        Titre = titre,
        Description = titre,
        TypeTache = type,
        EnfantId = enfantId,
        ValeurBase = valeurBase,
        FrequenceReinitialisation = FrequenceReinitialisationTache.Quotidienne,
        ExecutionMax = max,
        ExecutionFaite = faite,
        Statut = statut,
        Realisations = realisations.ToList(),
        UpdatedAt = DateTime.UtcNow,
    };
}
