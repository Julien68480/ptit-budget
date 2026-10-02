namespace Domain.Entites;

/// <summary>
/// Sous-document embarqué dans Recompense.ParEnfant (récompense Individuelle uniquement).
/// </summary>
public class EtatRecompenseEnfant
{
    public string EnfantId { get; set; } = string.Empty;
    public int Stock { get; set; }
    public int PrixActuel { get; set; }
    public StatutRecompense Statut { get; set; } = StatutRecompense.Disponible;
}