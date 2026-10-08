using Domain;

namespace Api.Dtos;

// Réponse de POST /realisation/{id}/refuser : { id, statut } (page 5).
public record RealisationRefuseeDto(string Id, StatutRealisation Statut);
