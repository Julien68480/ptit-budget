using Domain.Entites;

namespace Application.Taches;

// Les raisons métier possibles d'un refus de déclaration (traduites en codes HTTP par l'Api).
public enum ErreurDeclaration
{
    TacheIntrouvable,      // inexistante, ou Individuelle d'un autre enfant
    TacheIndisponible,     // Desactivee (hors saison)
    LimiteAtteinte,        // Individuelle Verrouillee
    CommuneDejaDeclaree,   // Commune Verrouillee (limite partagée atteinte)
}

// Le résultat d'une déclaration : soit une réalisation, soit une erreur, jamais les deux.
public record ResultatDeclaration(Realisation? Realisation, ErreurDeclaration? Erreur)
{
    public static ResultatDeclaration Reussite(Realisation realisation) => new(realisation, null);
    public static ResultatDeclaration Echec(ErreurDeclaration erreur) => new(null, erreur);
}
