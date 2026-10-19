namespace Api.Identite;

/// <summary>
/// Identité de l'appelant : SEUL endroit de l'API qui sait comment on identifie l'utilisateur.
/// Avant l'authentification : en-tête provisoire X-Enfant-Id. Depuis : claim "sub" du token,
/// déjà vérifié par le middleware JWT (signature, émetteur, audience, expiration).
/// </summary>
public static class Appelant
{
    // Toujours présent sur une route [Authorize] : sans token valide, la requête est refusée (401)
    // avant d'atteindre le controller. Une absence ici = route mal protégée, donc erreur de code.
    public static string Id(HttpContext contexte)
        => contexte.User.FindFirst("sub")?.Value
           ?? throw new InvalidOperationException("Identité absente : la route n'est pas protégée par [Authorize].");
}
