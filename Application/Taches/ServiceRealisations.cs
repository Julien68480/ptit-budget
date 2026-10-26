using Application.Interfaces;

namespace Application.Taches;

/// <summary>
/// Cas d'usage de l'US1 côté parent (réalisations). Le pendant de RealisationsController,
/// comme ServiceTaches l'est pour TachesController.
/// </summary>
public class ServiceRealisations
{
    private readonly ITacheRepository _taches;
    private readonly IEnfantRepository _enfants;

    public ServiceRealisations(ITacheRepository taches, IEnfantRepository enfants)
    {
        _taches = taches;
        _enfants = enfants;
    }

    // Réalisations à valider par le parent, de la plus ancienne à la plus récente.
    public Task<List<RealisationEnAttente>> ListerEnAttente()
        => _taches.ListerRealisationsEnAttente();

    // Validation d'une réalisation par le parent (page 6, « opérations sur deux documents ») :
    // l'étape qui peut échouer (la tâche) passe AVANT le crédit du solde.
    public async Task<ResultatValidation> Valider(string realisationId, int bonus)
    {
        // 1. Mise à jour conditionnelle de la tâche (réalisation encore DeclareeFaite)
        var realisation = await _taches.TenterValider(realisationId, bonus);
        if (realisation is null)
        {
            // Échec : rien n'a été modifié, rien n'est crédité. Diagnostic de la cause.
            var statut = await _taches.ObtenirStatutRealisation(realisationId);
            return ResultatValidation.Echec(statut is null
                ? ErreurRealisation.RealisationIntrouvable
                : ErreurRealisation.DejaTraitee);
        }

        // 2. Crédit du solde, seulement si l'étape 1 a réussi : jamais de double crédit.
        // Panne pendant le crédit : on remet la réalisation en attente AVANT de laisser passer l'erreur (500),
        // pour que le parent puisse la valider à nouveau (sinon : validée, mais jamais créditée).
        int? solde;
        try
        {
            solde = await _enfants.CrediterSolde(realisation.EnfantId, realisation.GainTotal!.Value);
        }
        catch
        {
            await _taches.AnnulerValidation(realisationId);
            throw;
        }
        if (solde is not null)
            return ResultatValidation.Reussite(realisation, solde.Value);

        // 3. Crédit refusé : compensation, la réalisation redevient DeclareeFaite (rien n'a été crédité).
        await _taches.AnnulerValidation(realisationId);

        // Enfant absent = incohérence de données (jamais de suppression dans le MVP) : erreur 500 visible.
        // Enfant présent = le crédit ferait dépasser le solde maximal (grands montants) : règle métier.
        if (await _enfants.ObtenirParId(realisation.EnfantId) is null)
            throw new InvalidOperationException($"Enfant introuvable pour la réalisation {realisationId}.");
        return ResultatValidation.Echec(ErreurRealisation.SoldeMaximalAtteint);
    }

    // Refus d'une réalisation par le parent : un seul document modifié (la tâche), aucun solde.
    public async Task<ResultatRefus> Refuser(string realisationId)
    {
        // Tentative atomique (statut Refusee + compteur -1 + éventuel retour à Disponible)
        var realisation = await _taches.TenterRefuser(realisationId);
        if (realisation is not null)
            return ResultatRefus.Reussite(realisation);

        // Échec : rien n'a été modifié. Diagnostic de la cause (même logique que Valider).
        var statut = await _taches.ObtenirStatutRealisation(realisationId);
        return ResultatRefus.Echec(statut is null
            ? ErreurRealisation.RealisationIntrouvable
            : ErreurRealisation.DejaTraitee);
    }
}
