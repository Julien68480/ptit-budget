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

    // Récompense qui contient cet achat, avec CET achat seulement dans Achats (pas tout l'historique),
    // ou null si aucun achat ne porte cet id. Sert à la validation, puis au diagnostic en cas d'échec.
    Task<Recompense?> ObtenirAvecAchat(string achatId);

    // Validation atomique : si l'achat est ENCORE EnAttenteDeValidation, le passe Validee, enregistre
    // le nouveau prix et déverrouille (racine si Commune, entrée parEnfant de l'acheteur si Individuelle).
    // Renvoie false si rien n'a été modifié.
    Task<bool> TenterValiderAchat(string recompenseId, string achatId, TypeRecompense type, string enfantId, int nouveauPrix);

    // Refus atomique : si l'achat est ENCORE EnAttenteDeValidation, le passe Refusee, restaure le stock (+ 1)
    // et déverrouille (racine si Commune, entrée parEnfant de l'acheteur si Individuelle) ; prix inchangé.
    // Renvoie le stock restant, ou null si rien n'a été modifié.
    Task<int?> TenterRefuserAchat(string recompenseId, string achatId, TypeRecompense type, string enfantId);

    // Compensation d'un refus dont le remboursement a échoué : si l'achat est ENCORE Refusee et la récompense
    // (ou l'entrée de l'acheteur) ENCORE Disponible avec du stock, remet l'achat EnAttenteDeValidation,
    // reprend le stock (- 1) et reverrouille. Renvoie false si rien n'a été modifié (état changé entre-temps).
    Task<bool> AnnulerRefusAchat(string recompenseId, string achatId, TypeRecompense type, string enfantId);

    // Récompenses candidates à la baisse d'inactivité : Communes Disponible et Individuelles ayant au moins
    // une entrée Disponible, AVEC leurs achats (la date du dernier achat décide de l'inactivité).
    Task<List<Recompense>> ListerPourBaisse();

    // Baisse conditionnelle : seulement si le prix est ENCORE celui qui a été lu et la récompense (ou l'entrée
    // de l'enfant, si enfantId est renseigné) ENCORE Disponible. Renvoie false si rien n'a été modifié.
    Task<bool> TenterBaisserPrix(string recompenseId, string? enfantId, int ancienPrix, int nouveauPrix);
}
