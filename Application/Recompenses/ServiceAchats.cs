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

    public ServiceAchats(IRecompenseRepository recompenses)
    {
        _recompenses = recompenses;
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
