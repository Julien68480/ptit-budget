namespace Domain.Entites;

public class Enfant
{
    public required string Id { get; set; }
    public required string Nom { get; set; }
    public required string Prenom { get; set; }
    public int Solde { get; set; }
}