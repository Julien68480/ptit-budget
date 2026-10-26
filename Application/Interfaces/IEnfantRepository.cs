using Domain.Entites;

namespace Application.Interfaces;

public interface IEnfantRepository
{
    Task<Enfant?> ObtenirParId(string id);
    // Insère l'enfant (son Id est renseigné par la base) ; renvoie false si le pseudo est déjà pris
    // (index unique) : rien n'a alors été créé. Pas de recherche préalable : c'est l'index qui tranche.
    Task<bool> TenterCreer(Enfant enfant);
    // Débit atomique, seulement si solde >= montant ; renvoie le nouveau solde,
    // ou null si le solde est insuffisant (ou l'enfant inexistant) : dans ce cas, rien n'a été modifié.
    Task<int?> TenterDebiterSolde(string enfantId, int montant);
    // Crédit atomique ($inc), seulement si le nouveau solde ne dépasse pas int.MaxValue ; renvoie le nouveau
    // solde, ou null si l'enfant n'existe pas ou si le crédit ferait déborder le solde (rien n'est alors modifié).
    Task<int?> CrediterSolde(string enfantId, int montant);
}