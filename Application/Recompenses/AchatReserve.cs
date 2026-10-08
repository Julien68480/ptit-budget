using Domain.Entites;

namespace Application.Recompenses;

// Résultat d'une réservation réussie : l'achat créé et le stock restant pour l'enfant.
public record AchatReserve(Achat Achat, int StockRestant);
