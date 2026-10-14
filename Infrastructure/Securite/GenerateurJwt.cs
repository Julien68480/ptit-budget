using System.Security.Claims;
using System.Text;
using Application.Interfaces;
using Domain.Entites;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Infrastructure.Securite;

/// <summary>
/// Adapter du port IGenerateurToken : fabrique un JWT signé en HS256 (clé symétrique partagée
/// entre la création et la vérification, toutes deux faites par l'API).
/// Contenu (payload) : sub = id, role, iss, aud, exp. Le payload est LISIBLE par tous
/// (simple base64) : on n'y met jamais de donnée secrète. Seule la signature empêche de le modifier.
/// </summary>
public class GenerateurJwt : IGenerateurToken
{
    private readonly ReglagesJwt _reglages;
    private readonly SigningCredentials _signature;

    public GenerateurJwt(ReglagesJwt reglages)
    {
        _reglages = reglages;
        _signature = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(reglages.Cle)), SecurityAlgorithms.HmacSha256);
    }

    public (string Token, int ExpiresIn) Generer(Utilisateur utilisateur)
    {
        var description = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, utilisateur.Id),   // qui
                new Claim("role", utilisateur.Role.ToString()),           // avec quels droits
            }),
            Issuer = _reglages.Emetteur,                                  // qui a émis le token
            Audience = _reglages.Audience,                                // à qui il est destiné
            Expires = DateTime.UtcNow.AddMinutes(_reglages.DureeMinutes), // jusqu'à quand
            SigningCredentials = _signature,
        };

        var token = new JsonWebTokenHandler().CreateToken(description);
        return (token, _reglages.DureeMinutes * 60);
    }
}
