using Application.Connexion;
using Domain;

namespace Api.Dtos;

// Réponse de POST /auth/login : exactement les champs du contrat (page 5), jamais le mot de passe ni son empreinte.
public record ConnexionDto(string Token, int ExpiresIn, Role Role, string Id)
{
    public static ConnexionDto Depuis(ResultatConnexion resultat) => new(
        resultat.Token, resultat.ExpiresIn, resultat.Role, resultat.Id);
}
