using Domain.Entites;

namespace Application.Taches;

// Les raisons métier possibles d'un refus de validation (traduites en codes HTTP par l'Api).
public enum ErreurValidation
{
    RealisationIntrouvable,   // aucune tâche ne contient cette réalisation
    DejaTraitee,              // réalisation déjà Validee ou Refusee
}

// Le résultat d'une validation : soit la réalisation validée + le nouveau solde, soit une erreur.
public record ResultatValidation(Realisation? Realisation, int? SoldeEnfant, ErreurValidation? Erreur)
{
    public static ResultatValidation Reussite(Realisation realisation, int soldeEnfant) => new(realisation, soldeEnfant, null);
    public static ResultatValidation Echec(ErreurValidation erreur) => new(null, null, erreur);
}
