using Application.Recompenses;

namespace Api.Dtos;

// Réponse de GET /achat/en-attente : { id, titre, enfant: { id, prenom }, prixPaye, dateAchat }.
public record AchatEnAttenteDto(string Id, string Titre, EnfantResumeDto Enfant, int PrixPaye, DateTime DateAchat)
{
    public static AchatEnAttenteDto Depuis(AchatEnAttente a) =>
        new(a.Id, a.Titre, new EnfantResumeDto(a.EnfantId, a.EnfantPrenom), a.PrixPaye, a.DateAchat);
}
