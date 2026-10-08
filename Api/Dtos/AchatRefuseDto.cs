using Domain;

namespace Api.Dtos;

// Réponse de POST /achat/{id}/refuser : { id, statut: Refusee, soldeEnfant, stockRestant } (page 5).
public record AchatRefuseDto(string Id, StatutAchat Statut, int SoldeEnfant, int StockRestant);
