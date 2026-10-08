using Domain;

namespace Api.Dtos;

// Réponse de POST /recompense/{id}/acheter : exactement les champs du contrat (page 5).
// Id = id de l'achat créé (à envoyer ensuite à /achat/{id}/valider ou /refuser).
public record AchatEffectueDto(
    string Id,
    StatutAchat Statut,
    int PrixPaye,
    int SoldeEnfant,
    int StockRestant);
