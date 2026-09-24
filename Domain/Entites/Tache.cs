namespace Domain.Entites;

public class Tache
{
    public required string Id { get; set; }
    public required string Titre { get; set; }
    public required string Description { get; set; }
    public required StatutTache Statut { get; set; }
    public TypeTache Type { get; private set; }
    public string? EnfantId { get; private set; }
    public required int ValeurBase { get; set; }
    public required FrequenceReinitialisationTache FrequenceReinitialisation { get; set; }
    public required int ExecutionMax { get; set; }
    public int ExecutionFaite { get; set; }
    public DateTime? UpdatedAt { get; set; }

    private Tache() { }

    public static Tache CreerCommune(string id, string titre, string description, int valeurBase, FrequenceReinitialisationTache frequence, int executionMax)
    {
        return new Tache
        {
            Id = id,
            Titre = titre,
            Description = description,
            Statut = StatutTache.Disponible,
            Type = TypeTache.Commune,
            EnfantId = null, // verrou : jamais rempli pour une Commune
            ValeurBase = valeurBase,
            FrequenceReinitialisation = frequence,
            ExecutionMax = executionMax
        };
    }

    public static Tache CreerIndividuelle(string id, string titre, string description, string enfantId, int valeurBase, FrequenceReinitialisationTache frequence, int executionMax)
    {
        return new Tache
        {
            Id = id,
            Titre = titre,
            Description = description,
            Statut = StatutTache.Disponible,
            Type = TypeTache.Individuelle,
            EnfantId = enfantId, // verrou : toujours rempli pour une Individuelle
            ValeurBase = valeurBase,
            FrequenceReinitialisation = frequence,
            ExecutionMax = executionMax
        };
    }
}