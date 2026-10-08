using Domain.Entites;

namespace Application.Taches;

// Le résultat d'un refus : soit la réalisation refusée, soit une erreur (pas de solde : un refus ne crédite rien).
public record ResultatRefus(Realisation? Realisation, ErreurRealisation? Erreur)
{
    public static ResultatRefus Reussite(Realisation realisation) => new(realisation, null);
    public static ResultatRefus Echec(ErreurRealisation erreur) => new(null, erreur);
}
