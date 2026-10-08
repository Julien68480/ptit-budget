using Application.Recompenses;
using Domain;
using Domain.Entites;

namespace Application.Interfaces;

public interface IRecompenseRepository
{
    // Récompenses visibles par cet enfant (toutes les Communes + les Individuelles ayant une entrée
    // pour lui dans parEnfant), SANS leur historique d'achats : projection faite côté MongoDB.
    Task<List<Recompense>> ListerVisiblesSansHistorique(string enfantId);

    // Lecture sans écriture ni historique : prix courant avant l'achat, puis diagnostic en cas d'échec.
    Task<Recompense?> ObtenirSansHistorique(string recompenseId);

    // Réservation atomique : si la récompense (ou l'entrée parEnfant de cet enfant, pour une Individuelle)
    // est Disponible avec un stock > 0, décrémente le stock, la verrouille et ajoute l'achat au prix payé.
    // Renvoie l'achat créé et le stock restant, ou null si une condition n'est pas remplie
    // (dans ce cas, rien n'a été modifié).
    Task<AchatReserve?> TenterReserver(string recompenseId, TypeRecompense type, string enfantId, int prix);

    // Achats EnAttenteDeValidation de toutes les récompenses, avec le prénom de l'enfant,
    // du plus ancien au plus récent (agrégation côté MongoDB).
    Task<List<AchatEnAttente>> ListerAchatsEnAttente();
}
