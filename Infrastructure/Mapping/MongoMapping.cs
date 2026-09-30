using Domain.Entites;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;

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
    private static bool _dejaConfigure;

    public static void Configurer()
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

        _dejaConfigure = true;
    }
}
