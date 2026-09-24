using Domain;

namespace Domain.Entites;

public class Tache
{
    public required string Id { get; set; }
    public required string Titre { get; set; }
    public required string Description { get; set; }
    public required StatutTache Statut { get; set; }
    public required TypeTache TypeTache { get; set; }
    public string? EnfantId { get; set; }
    public required int ValeurBase { get; set; }
    public required FrequenceReinitialisationTache FrequenceReinitialisation { get; set; }
    public required int ExecutionMax { get; set; }
    public int ExecutionFaite { get; set; }
    public DateTime? UpdatedAt { get; set; }
}