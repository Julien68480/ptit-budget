using Domain;

namespace Api.Dtos;

// Réponse de POST /achat/{id}/valider : { id, statut: Validee, nouveauPrix } (page 5).
public record AchatValideDto(string Id, StatutAchat Statut, int NouveauPrix);
