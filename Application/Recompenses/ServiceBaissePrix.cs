using Application.Interfaces;
using Domain;
using Domain.Entites;

namespace Application.Recompenses;

/// <summary>
/// Cas d'usage de la routine de baisse de prix par inactivité (US2, page 3) : pour toute récompense
/// non achetée depuis delai_inactivite_jours, prix = MAX(prix_min, prix_actuel - taux_diminution).
/// Appelé par la route POST /recompense/baisse-inactivite et par la tâche de fond quotidienne.
/// </summary>
public class ServiceBaissePrix
{
    private readonly IRecompenseRepository _recompenses;

    public ServiceBaissePrix(IRecompenseRepository recompenses)
    {
        _recompenses = recompenses;
    }

    public async Task<List<BaisseAppliquee>> Appliquer(DateTime maintenant)
    {
        var baisses = new List<BaisseAppliquee>();

        foreach (var recompense in await _recompenses.ListerPourBaisse())
        {
            if (recompense.TypeRecompense == TypeRecompense.Commune)
            {
                // Commune : un seul prix, partagé ; le dernier achat de n'importe quel enfant compte
                if (recompense.Statut == StatutRecompense.Disponible && recompense.PrixActuel is int prix)
                    await TenterBaisse(recompense, null, prix, recompense.Achats, maintenant, baisses);
            }
            else
            {
                // Individuelle : un prix par enfant ; seul le dernier achat de CET enfant compte
                foreach (var etat in recompense.ParEnfant ?? new List<EtatRecompenseEnfant>())
                {
                    if (etat.Statut == StatutRecompense.Disponible)
                        await TenterBaisse(recompense, etat.EnfantId, etat.PrixActuel,
                            recompense.Achats.Where(a => a.EnfantId == etat.EnfantId), maintenant, baisses);
                }
            }
        }

        return baisses;
    }

    // Règles du Domain (inactivité, puis plancher), puis écriture conditionnelle.
    private async Task TenterBaisse(Recompense recompense, string? enfantId, int prixActuel,
        IEnumerable<Achat> achats, DateTime maintenant, List<BaisseAppliquee> baisses)
    {
        var dernierAchat = achats.Select(a => (DateTime?)a.DateAchat).Max();   // null si jamais achetée
        if (!ServicePrixRecompense.EstInactive(dernierAchat, recompense.DelaiInactiviteJours, maintenant))
            return;

        var nouveauPrix = ServicePrixRecompense.BaissePrix(prixActuel, recompense.TauxDiminution, recompense.PrixMin);
        if (nouveauPrix == prixActuel)
            return;   // déjà au plancher : rien à écrire ni à annoncer

        if (await _recompenses.TenterBaisserPrix(recompense.Id, enfantId, prixActuel, nouveauPrix))
            baisses.Add(new BaisseAppliquee(recompense.Id, recompense.Titre, enfantId, prixActuel, nouveauPrix));
    }
}
