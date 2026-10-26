using System.Text.RegularExpressions;

namespace Api.Validation;

public static partial class CleIdempotence
{
    // Nom de l'en-tête HTTP (nom usuel, repris du brouillon de norme IETF « Idempotency-Key »).
    public const string EnTete = "Idempotency-Key";

    // Format accepté : 8 à 64 caractères parmi lettres, chiffres et tiret (un UUID en fait 36).
    // Suffisant pour une clé aléatoire, et rien qui puisse servir d'injection ou gonfler la base.
    public static bool EstValide(string cle) => Format().IsMatch(cle);

    [GeneratedRegex("^[A-Za-z0-9-]{8,64}$")]
    private static partial Regex Format();
}
