using Application.Taches;

namespace Api.Dtos;

// Réponse de GET /realisation/en-attente : { id, titre, enfant: { id, prenom }, dateDeclaration }.
public record RealisationEnAttenteDto(string Id, string Titre, EnfantResumeDto Enfant, DateTime DateDeclaration)
{
    public static RealisationEnAttenteDto Depuis(RealisationEnAttente r) =>
        new(r.Id, r.Titre, new EnfantResumeDto(r.EnfantId, r.EnfantPrenom), r.DateDeclaration);
}

// L'enfant tel qu'affiché au parent (réutilisable, ex. GET /achat/en-attente en US2).
public record EnfantResumeDto(string Id, string Prenom);
