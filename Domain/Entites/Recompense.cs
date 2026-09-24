using Domain;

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
    public int DelaiInactiviteJours { get; set; } // seuil d'inactivité déclenchant la baisse de prix
    public FrequenceReinitialisationStock FrequenceReinitialisationStock { get; set; } // Hebdomadaire / Mensuelle / Illimitee
    public int StockMax { get; set; } // valeur fixe définie par le parent, utilisée pour remettre Stock à niveau à la réinitialisation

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