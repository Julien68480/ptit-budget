using Domain.Entites;

namespace Application.Comptes;

// Les raisons possibles d'un refus de création de compte (traduites en codes HTTP par l'Api).
public enum ErreurCreationEnfant
{
    PseudoInvalide,        // format non respecté (400)
    MotDePasseInvalide,    // trop court ou plus de 72 octets (400)
    PseudoDejaPris,        // par un enfant ou par un parent (409)
}

// Le résultat d'une création : soit l'enfant créé, soit une erreur, jamais les deux.
public record ResultatCreationEnfant(Enfant? Enfant, ErreurCreationEnfant? Erreur)
{
    public static ResultatCreationEnfant Reussite(Enfant enfant) => new(enfant, null);
    public static ResultatCreationEnfant Echec(ErreurCreationEnfant erreur) => new(null, erreur);
}
