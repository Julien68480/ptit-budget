using Application.Interfaces;
using Domain;
using Domain.Entites;

namespace Application.Recompenses;

/// <summary>
/// Cas d'usage de l'US2 côté enfant. Le controller n'appelle que ce service,
/// jamais directement un repository.
/// </summary>
public class ServiceRecompenses
{
    private readonly IRecompenseRepository _recompenses;
    private readonly IEnfantRepository _enfants;

    public ServiceRecompenses(IRecompenseRepository recompenses, IEnfantRepository enfants)
    {
        _recompenses = recompenses;
        _enfants = enfants;
    }

    // Récompenses visibles par l'enfant, avec SON prix, SON stock et SON statut.
    public async Task<List<RecompenseVisible>> ListerPourEnfant(string enfantId)
    {
        var recompenses = await _recompenses.ListerVisiblesSansHistorique(enfantId);
        // Le repository ne renvoie que les Individuelles ayant une entrée pour cet enfant.
        return recompenses.Select(r => VuePour(r, enfantId) ?? throw DonneeIncoherente(r, "parEnfant")).ToList();
    }

    // Achat d'une récompense (page 6, ordre de compensation) :
    // 1. lecture du prix courant ; 2. débit conditionnel du solde ; 3. réservation atomique ;
    // 4. si la réservation échoue : remboursement, puis diagnostic de la cause.
    public async Task<ResultatAchat> Acheter(string recompenseId, string enfantId)
    {
        // 1. Lecture (sans écriture) : 404 et 422 « indisponible » détectés avant tout débit
        var recompense = await _recompenses.ObtenirSansHistorique(recompenseId);
        var vue = recompense is null ? null : VuePour(recompense, enfantId);
        if (vue is null)
            return ResultatAchat.Echec(ErreurAchat.RecompenseIntrouvable);
        if (vue.Statut == StatutRecompense.Desactivee)
            return ResultatAchat.Echec(ErreurAchat.RecompenseIndisponible);

        // 2. Débit conditionnel : l'étape qui peut échouer pour l'enfant passe avant la réservation
        var soldeApres = await _enfants.TenterDebiterSolde(enfantId, vue.PrixActuel);
        if (soldeApres is null)
            return ResultatAchat.Echec(ErreurAchat.SoldeInsuffisant);

        // 3. Réservation atomique (stock - 1, verrou, achat au prix payé).
        // Panne pendant la réservation (base injoignable...) : on rembourse AVANT de laisser passer l'erreur (500),
        // sinon l'enfant perdrait ses points sans rien avoir acheté.
        AchatReserve? reserve;
        try
        {
            reserve = await _recompenses.TenterReserver(recompenseId, vue.TypeRecompense, enfantId, vue.PrixActuel);
        }
        catch
        {
            await _enfants.CrediterSolde(enfantId, vue.PrixActuel);
            throw;
        }
        if (reserve is not null)
            return ResultatAchat.Reussite(reserve, soldeApres.Value);

        // 4. Échec : compensation (remboursement), PUIS diagnostic sur l'état actuel
        await _enfants.CrediterSolde(enfantId, vue.PrixActuel);
        return ResultatAchat.Echec(await DiagnostiquerReservation(recompenseId, enfantId));
    }

    // Cause d'échec de la réservation (page 6) : rupture de stock d'abord, verrou ensuite.
    // L'état a pu changer depuis l'étape 1 (ex. parent qui désactive) : on revérifie tout.
    private async Task<ErreurAchat> DiagnostiquerReservation(string recompenseId, string enfantId)
    {
        var recompense = await _recompenses.ObtenirSansHistorique(recompenseId);
        var vue = recompense is null ? null : VuePour(recompense, enfantId);

        if (vue is null)
            return ErreurAchat.RecompenseIntrouvable;
        if (vue.Statut == StatutRecompense.Desactivee)
            return ErreurAchat.RecompenseIndisponible;
        if (vue.Stock <= 0)
            return ErreurAchat.RuptureDeStock;

        // Verrouillée : par un autre enfant (Commune) ou par son propre achat en attente (Individuelle)
        return vue.TypeRecompense == TypeRecompense.Commune
            ? ErreurAchat.EnCoursDAchatParUnAutre
            : ErreurAchat.AchatDejaEnAttente;
    }

    // Règle métier (page 6) : Commune → état à la racine, partagé par tous les enfants ;
    // Individuelle → état propre à l'enfant, dans parEnfant (jamais celui d'un autre enfant).
    // Renvoie null pour une Individuelle sans entrée pour cet enfant (invisible pour lui).
    private static RecompenseVisible? VuePour(Recompense recompense, string enfantId)
    {
        if (recompense.TypeRecompense == TypeRecompense.Commune)
        {
            return new RecompenseVisible(recompense.Id, recompense.Titre, recompense.TypeRecompense,
                recompense.PrixActuel ?? throw DonneeIncoherente(recompense, "prix_actuel"),
                recompense.Stock ?? throw DonneeIncoherente(recompense, "stock"),
                recompense.Statut ?? throw DonneeIncoherente(recompense, "statut"));
        }

        var etat = recompense.ParEnfant?.SingleOrDefault(e => e.EnfantId == enfantId);
        return etat is null
            ? null
            : new RecompenseVisible(recompense.Id, recompense.Titre, recompense.TypeRecompense,
                etat.PrixActuel, etat.Stock, etat.Statut);
    }

    // Un document qui ne respecte pas le schéma de la page 6 est une erreur de données, pas un cas métier.
    private static InvalidOperationException DonneeIncoherente(Recompense recompense, string champ)
        => new($"Récompense {recompense.Id} : champ « {champ} » absent ou incohérent avec son type.");
}
