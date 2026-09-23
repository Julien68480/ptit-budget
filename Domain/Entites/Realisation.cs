namespace Domain.Entites;

public class Realisation
{
    public required string Id { get; set; }
    public required string EnfantId { get; set; }
    public required string TacheId { get; set; }
    public required DateTime DateDeclaration { get; set; }
    public required StatutRealisation Statut { get; set; }
    public int? GainTotal { get; set; }
    public DateTime? UpdatedAt { get; set; }
}