namespace Domain.Entites;

/// <summary>
/// Document de la collection "taches". Contient son historique de réalisations embarqué.
/// </summary>
public class Tache
{
    public string Id { get; set; } = string.Empty;
    public string Titre { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public StatutTache Statut { get; set; } = StatutTache.Disponible;
    public TypeTache TypeTache { get; set; }

    // Présent uniquement si TypeTache = Individuelle.
    public string? EnfantId { get; set; }

    public int ValeurBase { get; set; }
    public FrequenceReinitialisationTache FrequenceReinitialisation { get; set; }
    public int ExecutionMax { get; set; }
    public int ExecutionFaite { get; set; } = 0;

    // Sous-documents embarqués : jamais écrasés, une nouvelle entrée par déclaration.
    public List<Realisation> Realisations { get; set; } = new();

    // Nécessaire pour la synchronisation mobile.
    public DateTime? UpdatedAt { get; set; }
}