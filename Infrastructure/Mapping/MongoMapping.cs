using Domain.Entites;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;

namespace Infrastructure.Mapping;

/// <summary>
/// Configuration globale de la sérialisation C# ↔ BSON pour MongoDB.
///
/// Le driver stocke cette configuration dans des registres statiques, communs
/// à tout le processus : elle doit donc être faite une seule fois, avant la
/// première lecture/écriture en base. Appelée depuis AddInfrastructure.
///
/// Le mapping vit ici (Infrastructure) et non en attributs [BsonElement] sur
/// les entités, pour que Domain reste sans dépendance au driver MongoDB.
/// Noms des champs en base : voir page Confluence "6 - BDD".
/// </summary>
public static class MongoMapping
{
    // Évite un double enregistrement (ex. tests d'intégration qui démarrent
    // l'API plusieurs fois dans le même processus) : RegisterClassMap lève
    // une exception si une classe est enregistrée deux fois.
    // Le verrou protège le cas où plusieurs API démarrent en parallèle
    // (tests xUnit exécutés en parallèle) : test et écriture de _dejaConfigure
    // doivent être faits par un seul thread à la fois.
    private static readonly object _verrou = new();
    private static bool _dejaConfigure;

    public static void Configurer()
    {
        lock (_verrou)
        {
            if (_dejaConfigure)
            {
                return;
            }

            // --- 1. Conventions (toujours AVANT les BsonClassMap, sinon ignorées) ---
            var conventions = new ConventionPack
            {
                new CamelCaseElementNameConvention(),              // DateAchat -> dateAchat
                new EnumRepresentationConvention(BsonType.String), // enums stockés en texte ("Disponible"), pas en entier
                new IgnoreIfNullConvention(true),                  // champ null non écrit (ex. stock absent si Individuelle)
                new StringIdStoredAsObjectIdConvention()           // Id string en C#, ObjectId généré en base
            };

            // Filtre : uniquement nos entités, pas les classes internes du driver.
            ConventionRegistry.Register(
                "PtitBudget",
                conventions,
                type => type.Namespace == "Domain.Entites");

            // --- 2. Collection "utilisateurs" : hiérarchie Utilisateur -> Enfant / Parent ---

            // Champ discriminant "role" (valeur simple "Enfant" / "Parent") au lieu du "_t" par défaut.
            BsonSerializer.RegisterDiscriminatorConvention(
                typeof(Utilisateur),
                new ScalarDiscriminatorConvention("role"));

            BsonClassMap.RegisterClassMap<Utilisateur>(cm =>
            {
                cm.AutoMap();
                // Force l'écriture de "role" même quand on insère via IMongoCollection<Enfant> :
                // sans ça, le driver l'omet quand type déclaré = type réel.
                cm.SetDiscriminatorIsRequired(true);
            });

            // Valeurs de "role" fixées explicitement : renommer une classe C# ne casse pas les données existantes.
            BsonClassMap.RegisterClassMap<Enfant>(cm =>
            {
                cm.AutoMap();
                cm.SetDiscriminator("Enfant");
            });

            BsonClassMap.RegisterClassMap<Parent>(cm =>
            {
                cm.AutoMap();
                cm.SetDiscriminator("Parent");
            });

            // --- 3. Collection "taches" : Tache + sous-documents Realisation ---

            // Références vers utilisateurs._id : string en C#, ObjectId en base (même type que la cible,
            // sinon un filtre sur enfant_id ne trouverait rien).
            var referenceObjectId = new StringSerializer(BsonType.ObjectId);

            BsonClassMap.RegisterClassMap<Tache>(cm =>
            {
                cm.AutoMap();
                // Seules exceptions snake_case de la page 6, le reste suit la convention camelCase.
                cm.MapMember(t => t.TypeTache).SetElementName("type_tache");
                cm.MapMember(t => t.EnfantId).SetElementName("enfant_id").SetSerializer(referenceObjectId);
                cm.MapMember(t => t.ValeurBase).SetElementName("valeur_base");
                cm.MapMember(t => t.FrequenceReinitialisation).SetElementName("frequence_reinitialisation");
                cm.MapMember(t => t.ExecutionMax).SetElementName("execution_max");
                cm.MapMember(t => t.ExecutionFaite).SetElementName("execution_faite");
            });

            // Sous-document : son Id n'est PAS généré par le driver à l'insertion,
            // il doit être renseigné par le code (ObjectId.GenerateNewId().ToString()).
            BsonClassMap.RegisterClassMap<Realisation>(cm =>
            {
                cm.AutoMap();
                cm.MapMember(r => r.EnfantId).SetElementName("enfant_id").SetSerializer(referenceObjectId);
                // Pas de champ du tout quand la déclaration n'a pas de clé (pas de « cleIdempotence: null »).
                cm.MapMember(r => r.CleIdempotence).SetIgnoreIfNull(true);
            });

            // --- 4. Collection "recompenses" : Recompense + sous-documents EtatRecompenseEnfant et Achat ---

            BsonClassMap.RegisterClassMap<Recompense>(cm =>
            {
                cm.AutoMap();
                // Seules exceptions snake_case de la page 6, le reste suit la convention camelCase.
                cm.MapMember(r => r.TypeRecompense).SetElementName("type_recompense");
                cm.MapMember(r => r.PrixMin).SetElementName("prix_min");
                cm.MapMember(r => r.PrixMax).SetElementName("prix_max");
                cm.MapMember(r => r.TauxAugmentation).SetElementName("taux_augmentation");
                cm.MapMember(r => r.TauxDiminution).SetElementName("taux_diminution");
                cm.MapMember(r => r.DelaiInactiviteJours).SetElementName("delai_inactivite_jours");
                cm.MapMember(r => r.FrequenceReinitialisationStock).SetElementName("frequence_reinitialisation_stock");
                cm.MapMember(r => r.StockMax).SetElementName("stock_max");
                cm.MapMember(r => r.PrixActuel).SetElementName("prix_actuel");
            });

            // Sous-document sans Id : identifié par enfant_id (un élément par enfant).
            BsonClassMap.RegisterClassMap<EtatRecompenseEnfant>(cm =>
            {
                cm.AutoMap();
                cm.MapMember(e => e.EnfantId).SetElementName("enfant_id").SetSerializer(referenceObjectId);
                cm.MapMember(e => e.PrixActuel).SetElementName("prix_actuel");
            });

            // Sous-document : comme Realisation, son Id doit être renseigné par le code.
            BsonClassMap.RegisterClassMap<Achat>(cm =>
            {
                cm.AutoMap();
                cm.MapMember(a => a.EnfantId).SetElementName("enfant_id").SetSerializer(referenceObjectId);
            });

            _dejaConfigure = true;
        }
    }
}
