namespace Domain.Entites;

public class Recompense
{
    public required string Id { get; set; }
    public required string Titre { get; set; }
    public required TypeRecompense TypeRecompense { get; set; } // enum: Individuelle / Commune

    public int PrixMin { get; set; }
    public int PrixMax { get; set; }
    public int TauxAugmentation { get; set; }
    public int TauxDiminution { get; set; }

    // Utilisés uniquement si TypeRecompense == Commune
    public int? Stock { get; set; }
    public int? PrixActuel { get; set; }
    public StatutRecompense? Statut { get; set; }

    // Utilisé uniquement si TypeRecompense == Individuelle
    public List<EtatRecompenseEnfant>? ParEnfant { get; set; }
}

public class EtatRecompenseEnfant
{
    public required string EnfantId { get; set; }
    public int Stock { get; set; }
    public int PrixActuel { get; set; }
    public StatutRecompense Statut { get; set; }
}