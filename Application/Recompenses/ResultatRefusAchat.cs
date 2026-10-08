namespace Application.Recompenses;

// Soit un refus réussi (id de l'achat + solde remboursé + stock restauré), soit une erreur, jamais les deux.
public record ResultatRefusAchat(string? AchatId, int? SoldeEnfant, int? StockRestant, ErreurAchatParent? Erreur)
{
    public static ResultatRefusAchat Reussite(string achatId, int soldeEnfant, int stockRestant)
        => new(achatId, soldeEnfant, stockRestant, null);

    public static ResultatRefusAchat Echec(ErreurAchatParent erreur) => new(null, null, null, erreur);
}
