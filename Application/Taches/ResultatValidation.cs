using Domain.Entites;

namespace Application.Taches;

// Le résultat d'une validation : soit la réalisation validée + le nouveau solde, soit une erreur.
public record ResultatValidation(Realisation? Realisation, int? SoldeEnfant, ErreurRealisation? Erreur)
{
    public static ResultatValidation Reussite(Realisation realisation, int soldeEnfant) => new(realisation, soldeEnfant, null);
    public static ResultatValidation Echec(ErreurRealisation erreur) => new(null, null, erreur);
}
