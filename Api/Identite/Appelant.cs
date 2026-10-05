namespace Api.Identite;

/// <summary>
/// Identité de l'appelant : SEUL endroit de l'API qui sait comment on identifie l'enfant.
/// </summary>
public static class Appelant
{
    // Provisoire : en-tête X-Enfant-Id. Après l'authentification (FR403-773) : lecture du token.
    public static string? EnfantId(HttpContext contexte)
        => contexte.Request.Headers["X-Enfant-Id"].FirstOrDefault();
}
