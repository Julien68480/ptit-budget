namespace Infrastructure.Securite;

// Réglages du JWT, lus dans la configuration (variables JWT_CLE, JWT_EMETTEUR, JWT_AUDIENCE).
// La clé ne doit jamais être écrite dans le code ni commitée : elle vient du .env.
public record ReglagesJwt(string Cle, string Emetteur, string Audience, int DureeMinutes = 60);
