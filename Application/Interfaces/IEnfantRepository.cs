using Domain.Entites;

namespace Application.Interfaces;

public interface IEnfantRepository
{
    Task<Enfant?> ObtenirParId(string id);
    Task CreerAsync(Enfant enfant);
    Task<bool> TenterDebiterSolde(string enfantId, int montant);
    // Crédit atomique ($inc) ; renvoie le nouveau solde, ou null si l'enfant n'existe pas.
    Task<int?> CrediterSolde(string enfantId, int montant);
}