using Domain;

namespace Application.Connexion;

// Connexion réussie : ce que l'Api renvoie au client (page 5).
public record ResultatConnexion(string Token, int ExpiresIn, Role Role, string Id);
