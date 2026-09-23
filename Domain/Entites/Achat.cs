namespace Domain.Entites;

public class Achat
{
    public required string Id { get; set; }
    public required string EnfantId { get; set; }
    public required string RecompenseId { get; set; }
    public required DateTime DateAchat { get; set; }
    public required int PrixPaye { get; set; }
    public required StatutAchat Statut { get; set; }
    public DateTime? UpdatedAt { get; set; }
}