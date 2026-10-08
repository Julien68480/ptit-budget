using Domain.Entites;

namespace Application.Interfaces;

public interface IEnfantRepository
{
    Task<Enfant?> ObtenirParId(string id);
    Task CreerAsync(Enfant enfant);
    // Débit atomique, seulement si solde >= montant ; renvoie le nouveau solde,
    // ou null si le solde est insuffisant (ou l'enfant inexistant) : dans ce cas, rien n'a été modifié.
    Task<int?> TenterDebiterSolde(string enfantId, int montant);
    // Crédit atomique ($inc) ; renvoie le nouveau solde, ou null si l'enfant n'existe pas.
    Task<int?> CrediterSolde(string enfantId, int montant);
}