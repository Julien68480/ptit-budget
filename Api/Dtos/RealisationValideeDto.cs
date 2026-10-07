using Domain;

namespace Api.Dtos;

// Réponse de POST /realisation/{id}/valider : { id, statut, soldeEnfant } (page 5).
public record RealisationValideeDto(string Id, StatutRealisation Statut, int SoldeEnfant);
