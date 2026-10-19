using Domain.Entites;

namespace Application.Interfaces;

// Port de création du token d'authentification : le cas d'usage « login » demande un token
// sans savoir comment il est fabriqué (JWT signé, dans Infrastructure).
public interface IGenerateurToken
{
    // Token portant l'id et le rôle de l'utilisateur, et sa durée de validité en secondes.
    (string Token, int ExpiresIn) Generer(Utilisateur utilisateur);
}
