using Domain.Entites;

namespace Application.Interfaces;

public interface IEnfantRepository
{
    Task<Enfant?> ObtenirParId(string id);
    Task CreerAsync(Enfant enfant);
    Task<bool> TenterDebiterSolde(string enfantId, int montant);
    Task CrediterSolde(string enfantId, int montant);
}