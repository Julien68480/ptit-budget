using Application.Interfaces;
using Domain;
using Domain.Entites;

namespace Application.Recompenses;

/// <summary>
/// Cas d'usage de l'US2 côté parent (achats). Le pendant de AchatsController,
/// comme ServiceRealisations l'est pour RealisationsController.
/// </summary>
public class ServiceAchats
{
    private readonly IRecompenseRepository _recompenses;
    private readonly IEnfantRepository _enfants;

    public ServiceAchats(IRecompenseRepository recompenses, IEnfantRepository enfants)
    {
        _recompenses = recompenses;
        _enfants = enfants;
    }

    // Achats à délivrer par le parent, du plus ancien au plus récent.
    public Task<List<AchatEnAttente>> ListerEnAttente()
        => _recompenses.ListerAchatsEnAttente();

    // Validation de la délivrance (page 6) : achat Validee, hausse du prix, déverrouillage,
    // en une seule opération sur la récompense ; ni le solde ni le stock ne changent.
    public async Task<ResultatValidationAchat> Valider(string achatId)
    {
        // 1. Lecture de la récompense, avec uniquement cet achat
        var recompense = await _recompenses.ObtenirAvecAchat(achatId);
        var achat = recompense?.Achats.SingleOrDefault(a => a.Id == achatId);
        if (recompense is null || achat is null)
            return ResultatValidationAchat.Echec(ErreurAchatParent.AchatIntrouvable);
        if (achat.Statut != StatutAchat.EnAttenteDeValidation)
            return ResultatValidationAchat.Echec(ErreurAchatParent.DejaTraite);

        // 2. Règle métier du Domain (testée en TDD) : prix = MIN(prix_max, prix_actuel + taux_augmentation),
        //    à partir du prix de l'acheteur (racine si Commune, son entrée parEnfant si Individuelle)
        var nouveauPrix = ServicePrixRecompense.HaussePrix(
            PrixActuelDeLAcheteur(recompense, achat.EnfantId), recompense.TauxAugmentation, recompense.PrixMax);

        // 3. Mise à jour atomique, seulement si l'achat est ENCORE en attente (protège du double clic)
        if (await _recompenses.TenterValiderAchat(recompense.Id, achatId, recompense.TypeRecompense, achat.EnfantId, nouveauPrix))
            return ResultatValidationAchat.Reussite(achatId, nouveauPrix);

        // 4. Échec : l'état a changé entre la lecture et l'écriture (validation simultanée) → diagnostic
        var apres = await _recompenses.ObtenirAvecAchat(achatId);
        return ResultatValidationAchat.Echec(apres is null ? ErreurAchatParent.AchatIntrouvable : ErreurAchatParent.DejaTraite);
    }

    // Refus de la délivrance (page 6, « opérations sur deux documents ») : l'étape qui peut échouer
    // (la récompense, achat encore en attente) passe AVANT le remboursement du solde.
    public async Task<ResultatRefusAchat> Refuser(string achatId)
    {
        // 1. Lecture de l'achat (type de récompense, acheteur, prix payé)
        var recompense = await _recompenses.ObtenirAvecAchat(achatId);
        var achat = recompense?.Achats.SingleOrDefault(a => a.Id == achatId);
        if (recompense is null || achat is null)
            return ResultatRefusAchat.Echec(ErreurAchatParent.AchatIntrouvable);
        if (achat.Statut != StatutAchat.EnAttenteDeValidation)
            return ResultatRefusAchat.Echec(ErreurAchatParent.DejaTraite);

        // 2. Mise à jour conditionnelle de la récompense : achat Refusee, stock + 1, déverrouillage
        var stockRestant = await _recompenses.TenterRefuserAchat(recompense.Id, achatId, recompense.TypeRecompense, achat.EnfantId);
        if (stockRestant is null)
        {
            // L'état a changé entre la lecture et l'écriture (refus simultané) → diagnostic
            var apres = await _recompenses.ObtenirAvecAchat(achatId);
            return ResultatRefusAchat.Echec(apres is null ? ErreurAchatParent.AchatIntrouvable : ErreurAchatParent.DejaTraite);
        }

        // 3. Remboursement du prix PAYÉ (figé à l'achat), pas du prix actuel
        int? solde;
        try
        {
            solde = await _enfants.CrediterSolde(achat.EnfantId, achat.PrixPaye);
        }
        catch
        {
            // Panne pendant le remboursement : on annule le refus (achat de nouveau en attente) AVANT
            // de laisser passer l'erreur (500), pour que le parent puisse refuser à nouveau et rembourser.
            await AnnulerRefus(recompense, achat);
            throw;
        }
        if (solde is null)
        {
            // Enfant introuvable (ou solde au maximum) : incohérence de données, erreur 500 visible.
            await AnnulerRefus(recompense, achat);
            throw new InvalidOperationException(
                $"Achat {achatId} : remboursement impossible pour l'enfant {achat.EnfantId}, refus annulé.");
        }

        return ResultatRefusAchat.Reussite(achatId, solde.Value, stockRestant.Value);
    }

    // Compensation du refus. Si elle échoue aussi (la récompense a été rachetée entre-temps), l'achat reste
    // refusé SANS remboursement : on le signale dans l'erreur (journal de l'API) pour un remboursement à la main.
    private async Task AnnulerRefus(Recompense recompense, Achat achat)
    {
        if (!await _recompenses.AnnulerRefusAchat(recompense.Id, achat.Id, recompense.TypeRecompense, achat.EnfantId))
            throw new InvalidOperationException(
                $"Achat {achat.Id} refusé mais NON remboursé ({achat.PrixPaye} points à rendre à l'enfant {achat.EnfantId}) : " +
                "remboursement et annulation du refus impossibles, à corriger à la main.");
    }

    private static int PrixActuelDeLAcheteur(Recompense recompense, string enfantId)
    {
        var prix = recompense.TypeRecompense == TypeRecompense.Commune
            ? recompense.PrixActuel
            : recompense.ParEnfant?.SingleOrDefault(e => e.EnfantId == enfantId)?.PrixActuel;

        // Un achat sans état correspondant ne respecte pas le schéma de la page 6 : erreur de données.
        return prix ?? throw new InvalidOperationException(
            $"Récompense {recompense.Id} : prix actuel introuvable pour l'acheteur {enfantId}.");
    }
}
