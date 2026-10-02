namespace Domain.Entites;

public class Enfant : Utilisateur
{
    public override Role Role => Role.Enfant;

    // Modifié uniquement par $inc atomique côté repository.
    public int Solde { get; set; }
}