using Application.Taches;
using Domain;
using Domain.Entites;

namespace Application.Interfaces;

public interface ITacheRepository
{
    // Tâches visibles par cet enfant (ses tâches Individuelles + toutes les Communes),
    // SANS leur historique de réalisations : projection faite côté MongoDB.
    Task<List<Tache>> ListerVisiblesSansHistorique(string enfantId);

    // Déclaration atomique : si la tâche est Disponible, visible par l'enfant et sous sa limite,
    // incrémente le compteur, ajoute une réalisation DeclareeFaite et verrouille la tâche si la
    // limite est atteinte. Renvoie la réalisation créée, ou null si une condition n'est pas
    // remplie (dans ce cas, rien n'a été modifié).
    // Avec une clé d'idempotence : la condition « aucune réalisation de cet enfant ne porte déjà
    // cette clé » est testée dans la MÊME opération atomique (jamais deux réalisations pour une clé).
    Task<Realisation?> TenterDeclarer(string tacheId, string enfantId, string? cleIdempotence = null);

    // Réalisation de cet enfant déjà créée avec cette clé, ou null : sert au diagnostic quand
    // TenterDeclarer échoue, pour reconnaître une déclaration renvoyée (déjà prise en compte).
    Task<Realisation?> ObtenirRealisationParCle(string tacheId, string enfantId, string cleIdempotence);

    // Lecture de diagnostic, sans écriture ni historique : utilisée uniquement après un échec
    // de TenterDeclarer, pour déterminer la cause (404, 409 ou 422).
    Task<Tache?> ObtenirSansHistorique(string tacheId);

    // Réalisations DeclareeFaite de toutes les tâches, avec le prénom de l'enfant,
    // de la plus ancienne à la plus récente (agrégation côté MongoDB).
    Task<List<RealisationEnAttente>> ListerRealisationsEnAttente();

    // Validation atomique : si la réalisation existe et est encore DeclareeFaite, la passe Validee
    // et fige son gain (valeur de base de la tâche + bonus). Renvoie la réalisation validée
    // (avec son EnfantId et son GainTotal), ou null si rien n'a été modifié.
    Task<Realisation?> TenterValider(string realisationId, int bonus);

    // Compensation d'une validation dont le crédit a échoué : remet la réalisation (encore Validee)
    // en DeclareeFaite, sans gain. Le parent pourra la valider à nouveau.
    Task AnnulerValidation(string realisationId);

    // Diagnostic : statut actuel de la réalisation, ou null si elle n'existe pas.
    Task<StatutRealisation?> ObtenirStatutRealisation(string realisationId);

    // Refus atomique : si la réalisation existe et est encore DeclareeFaite, la passe Refusee et
    // décrémente le compteur ; une tâche Verrouillee repassée sous sa limite redevient Disponible
    // (une tâche Desactivee le reste). Renvoie la réalisation refusée, ou null si rien n'a été modifié.
    Task<Realisation?> TenterRefuser(string realisationId);
}
