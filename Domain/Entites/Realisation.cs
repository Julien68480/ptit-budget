namespace Domain.Entites;

/// <summary>
/// Sous-document embarqué dans Tache.Realisations.
/// Pas de TacheId : la tâche parente est le document qui la contient.
/// </summary>
public class Realisation
{
    // Permet de cibler une réalisation précise lors de la validation.
    public string Id { get; set; } = string.Empty;
    public string EnfantId { get; set; } = string.Empty;
    public DateTime DateDeclaration { get; set; }
    public StatutRealisation Statut { get; set; } = StatutRealisation.DeclareeFaite;

    // Snapshot figé à la validation (valeur de base + bonus parental éventuel).
    public int? GainTotal { get; set; }
}