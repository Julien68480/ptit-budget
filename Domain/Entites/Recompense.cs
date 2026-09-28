namespace Domain.Entites;

/// <summary>
/// Document de la collection "recompenses", discriminé par TypeRecompense :
/// - Commune      : Stock / PrixActuel / Statut à la racine, ParEnfant = null
/// - Individuelle : ParEnfant rempli (un élément par enfant), champs racine = null
/// Les achats sont embarqués pour les deux types.
/// </summary>
public class Recompense
{
    public string Id { get; set; } = string.Empty;
    public string Titre { get; set; } = string.Empty;
    public TypeRecompense TypeRecompense { get; set; }

    public int PrixMin { get; set; }
    public int PrixMax { get; set; }
    public int TauxAugmentation { get; set; }
    public int TauxDiminution { get; set; }
    public int DelaiInactiviteJours { get; set; }

    public FrequenceReinitialisationStock FrequenceReinitialisationStock { get; set; }
    public int StockMax { get; set; }

    // Uniquement si Commune.
    public int? Stock { get; set; }
    public int? PrixActuel { get; set; }
    public StatutRecompense? Statut { get; set; }

    // Uniquement si Individuelle.
    public List<EtatRecompenseEnfant>? ParEnfant { get; set; }

    // Historique des achats (sous-documents embarqués).
    public List<Achat> Achats { get; set; } = new();

    // Nécessaire pour la synchronisation mobile.
    public DateTime? UpdatedAt { get; set; }
}