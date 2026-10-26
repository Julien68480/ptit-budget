namespace Domain.Entites;

/// <summary>
/// Sous-document embarqué dans Tache.Realisations.
/// Pas de TacheId : la tâche parente est le document qui la contient.
/// </summary>
public class Realisation
{
    // Bonus parental maximal (décision du 26/10/2026, retour de l'encadrant sur les grands montants) :
    // évite le débordement de valeur de base + bonus, et la faute de frappe (10000 au lieu de 10).
    public const int BonusMax = 1000;

    // Permet de cibler une réalisation précise lors de la validation.
    public string Id { get; set; } = string.Empty;
    public string EnfantId { get; set; } = string.Empty;
    public DateTime DateDeclaration { get; set; }
    public StatutRealisation Statut { get; set; } = StatutRealisation.DeclareeFaite;

    // Snapshot figé à la validation (valeur de base + bonus parental éventuel).
    public int? GainTotal { get; set; }

    // Clé d'idempotence envoyée par l'application (en-tête Idempotency-Key, décision du 26/10/2026) :
    // une déclaration faite hors ligne puis renvoyée plusieurs fois ne crée qu'une seule réalisation.
    // Absente (null) pour une déclaration envoyée sans clé.
    public string? CleIdempotence { get; set; }
}