using MongoDB.Bson;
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

    private static bool _dejaConfigure;

    public static void Configurer()
    {
        if (_dejaConfigure)
        {
            return;
        }

        // --- 1. Conventions ---
        var conventions = new ConventionPack
        {
            new CamelCaseElementNameConvention(),              // DateAchat -> dateAchat
            new EnumRepresentationConvention(BsonType.String), // enums stockés en texte ("Disponible"), pas en entier
            new IgnoreIfNullConvention(true),                  // champ null non écrit (ex. stock absent si Individuelle)
            new StringIdStoredAsObjectIdConvention()           // Id string en C#, ObjectId généré en base
        };

        ConventionRegistry.Register(
            "PtitBudget",
            conventions,
            type => type.Namespace == "Domain.Entites");

        // --- 2. BsonClassMap  ---

        _dejaConfigure = true;
    }
}