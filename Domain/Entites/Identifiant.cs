namespace Domain.Entites;

public class Identifiant
{
    public required string Id { get; set; }
    public required string Pseudo { get; set; }
    public required string Mdp { get; set; }
    public required Role Role { get; set; }
    public required string UtilisateurId { get; set; }
}