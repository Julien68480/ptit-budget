namespace Domain.Entites;

public class Recompense
{
    public required string Id { get; set; }
    public required string Titre { get; set; }
    public TypeRecompense Type { get; private set; }

    public int PrixMin { get; set; }
    public int PrixMax { get; set; }
    public int TauxAugmentation { get; set; }
    public int TauxDiminution { get; set; }
    public int DelaiInactiviteJours { get; set; }
    public FrequenceReinitialisationStock FrequenceReinitialisationStock { get; set; }
    public int StockMax { get; set; }

    // Utilisés uniquement si Type == Commune
    public int? Stock { get; private set; }
    public int? PrixActuel { get; private set; }
    public StatutRecompense? Statut { get; private set; }

    // Utilisé uniquement si Type == Individuelle
    public List<EtatRecompenseEnfant>? ParEnfant { get; private set; }

    // Constructeur privé : impossible de créer un Recompense "à la main" en dehors des fabriques ci-dessous
    private Recompense() { }

    public static Recompense CreerCommune(string id, string titre, int stockInitial, int prixInitial)
    {
        return new Recompense
        {
            Id = id,
            Titre = titre,
            Type = TypeRecompense.Commune,
            Stock = stockInitial,
            PrixActuel = prixInitial,
            Statut = StatutRecompense.Disponible,
            ParEnfant = null // verrou : jamais rempli pour une Commune
        };
    }

    public static Recompense CreerIndividuelle(string id, string titre, List<EtatRecompenseEnfant> etatsParEnfant)
    {
        return new Recompense
        {
            Id = id,
            Titre = titre,
            Type = TypeRecompense.Individuelle,
            ParEnfant = etatsParEnfant,
            Stock = null, PrixActuel = null, Statut = null // verrou : jamais remplis pour une Individuelle
        };
    }
}

public class EtatRecompenseEnfant
{
    public required string EnfantId { get; set; }
    public int Stock { get; set; }
    public int PrixActuel { get; set; }
    public StatutRecompense Statut { get; set; }
}