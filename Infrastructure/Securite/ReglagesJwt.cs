using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Infrastructure.Securite;

// Réglages du JWT, lus dans la configuration (variables JWT_CLE, JWT_EMETTEUR, JWT_AUDIENCE).
// La clé ne doit jamais être écrite dans le code ni commitée : elle vient du .env.
public record ReglagesJwt(string Cle, string Emetteur, string Audience, int DureeMinutes = 60)
{
    public SymmetricSecurityKey CleDeSignature => new(Encoding.UTF8.GetBytes(Cle));

    // Ce que l'API vérifie sur chaque token reçu : construit ICI, à partir des mêmes réglages que la
    // création (GenerateurJwt), pour que création et vérification ne puissent pas diverger.
    public TokenValidationParameters ParametresDeValidation() => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = CleDeSignature,   // signature : refuse un token modifié, signé ailleurs ou non signé
        ValidIssuer = Emetteur,              // iss : émis par notre API
        ValidAudience = Audience,            // aud : destiné à notre application
        ValidateLifetime = true,             // exp : refuse un token expiré...
        ClockSkew = TimeSpan.Zero,           // ...sans les 5 minutes de tolérance accordées par défaut
        NameClaimType = "sub",
        RoleClaimType = "role",              // [Authorize(Roles = "Parent")] lit le claim "role"
    };
}
