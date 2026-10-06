using Domain;

namespace Api.Dtos;

// Réponse de POST /tache/{id}/declarer : la réalisation créée (page 5), id utilisé ensuite par le parent.
public record RealisationDeclareeDto(string Id, StatutRealisation Statut);
