using System.Diagnostics.CodeAnalysis;
using MongoDB.Bson;

namespace Api.Validation;

public static class Identifiant
{
    // Format attendu par la base (ObjectId : 24 caractères hexadécimaux).
    // Seul endroit de l'API qui le sait : si le format change, on ne modifie que ceci.
    public static bool EstValide([NotNullWhen(true)] string? id)
        => ObjectId.TryParse(id, out _);
}
