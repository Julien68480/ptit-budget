namespace Domain.Entites;

/// <summary>
/// Sous-document embarqué dans Recompense.Achats.
/// Pas de RecompenseId : la récompense parente est le document qui le contient.
/// </summary>
public class Achat
{
    // Permet de cibler un achat précis lors de la validation / du refus.
    public string Id { get; set; } = string.Empty;
    public string EnfantId { get; set; } = string.Empty;
    public DateTime DateAchat { get; set; }

    // Snapshot figé au moment de l'achat.
    public int PrixPaye { get; set; }
    public StatutAchat Statut { get; set; } = StatutAchat.EnAttenteDeValidation;
}