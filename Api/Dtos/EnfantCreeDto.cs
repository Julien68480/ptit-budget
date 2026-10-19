using Domain.Entites;

namespace Api.Dtos;

// Réponse de POST /enfant (page 5) : jamais le mot de passe ni son empreinte.
public record EnfantCreeDto(string Id, string Pseudo, string Nom, string Prenom, int Solde)
{
    public static EnfantCreeDto Depuis(Enfant enfant)
        => new(enfant.Id, enfant.Pseudo, enfant.Nom, enfant.Prenom, enfant.Solde);
}
