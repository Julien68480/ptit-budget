using Domain.Entites;

namespace Application.Recompenses;

// Causes métier d'échec d'un achat, traduites en codes HTTP par l'Api (page 5).
public enum ErreurAchat
{
    RecompenseIntrouvable,      // 404 : inexistante, ou Individuelle sans entrée pour cet enfant
    RecompenseIndisponible,     // 422 : Desactivee
    SoldeInsuffisant,           // 422
    RuptureDeStock,             // 422 (solde remboursé)
    EnCoursDAchatParUnAutre,    // 409 : Commune verrouillée par l'achat d'un autre enfant (solde remboursé)
    AchatDejaEnAttente,         // 409 : Individuelle verrouillée par un achat de cet enfant (solde remboursé)
}

// Soit un achat réussi (Achat + solde + stock restant), soit une erreur, jamais les deux.
public record ResultatAchat(Achat? Achat, int? SoldeEnfant, int? StockRestant, ErreurAchat? Erreur)
{
    public static ResultatAchat Reussite(AchatReserve reserve, int soldeEnfant)
        => new(reserve.Achat, soldeEnfant, reserve.StockRestant, null);

    public static ResultatAchat Echec(ErreurAchat erreur) => new(null, null, null, erreur);
}
