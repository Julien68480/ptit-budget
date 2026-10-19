using Domain.Entites;

namespace Application.Interfaces;

// Accès à tous les utilisateurs (parents ET enfants), contrairement à IEnfantRepository.
public interface IUtilisateurRepository
{
    // Pseudo attendu déjà normalisé (Utilisateur.NormaliserPseudo) ; null si aucun compte.
    Task<Utilisateur?> TrouverParPseudo(string pseudo);
}
