using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Api.IntegrationTests;

/// <summary>
/// Fabrique des tokens pour les tests, signés par défaut avec les réglages fictifs de FabriqueApi
/// (donc acceptés par l'API). Chaque paramètre peut être faussé pour tester un refus (étape 9).
/// Évite de passer par POST /auth/login dans chaque test : un test de tâche n'a pas à créer un compte.
/// </summary>
public static class JetonsDeTest
{
    public static string Creer(string id, string role,
        string cle = FabriqueApi.JwtCle,
        string emetteur = FabriqueApi.JwtEmetteur,
        string audience = FabriqueApi.JwtAudience,
        DateTime? expiration = null,
        bool signe = true)
    {
        var expire = expiration ?? DateTime.UtcNow.AddMinutes(60);
        var description = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, id),
                new Claim("role", role),
            }),
            Issuer = emetteur,
            Audience = audience,
            // NotBefore et IssuedAt avant l'expiration, sinon un token expiré ne pourrait pas être fabriqué
            NotBefore = expire.AddHours(-2),
            IssuedAt = expire.AddHours(-2),
            Expires = expire,
            // signe = false : token « alg: none », sans signature (attaque classique)
            SigningCredentials = signe
                ? new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cle)), SecurityAlgorithms.HmacSha256)
                : null,
        };
        return new JsonWebTokenHandler().CreateToken(description);
    }

    // Change le contenu (payload) d'un token SANS refaire la signature : ce que tenterait un tricheur.
    public static string ModifierPayload(string token, string ancien, string nouveau)
    {
        var parties = token.Split('.');
        var payload = Base64UrlEncoder.Decode(parties[1]).Replace(ancien, nouveau);
        return $"{parties[0]}.{Base64UrlEncoder.Encode(payload)}.{parties[2]}";
    }
}
