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

    public ServiceRecompenses(IRecompenseRepository recompenses)
    {
        _recompenses = recompenses;
    }

    // Récompenses visibles par l'enfant, avec SON prix, SON stock et SON statut.
    public async Task<List<RecompenseVisible>> ListerPourEnfant(string enfantId)
    {
        var recompenses = await _recompenses.ListerVisiblesSansHistorique(enfantId);
        return recompenses.Select(r => VuePour(r, enfantId)).ToList();
    }

    // Règle métier (page 6) : Commune → état à la racine, partagé par tous les enfants ;
    // Individuelle → état propre à l'enfant, dans parEnfant (jamais celui d'un autre enfant).
    private static RecompenseVisible VuePour(Recompense recompense, string enfantId)
    {
        if (recompense.TypeRecompense == TypeRecompense.Commune)
        {
            return new RecompenseVisible(recompense.Id, recompense.Titre, recompense.TypeRecompense,
                recompense.PrixActuel ?? throw DonneeIncoherente(recompense, "prix_actuel"),
                recompense.Stock ?? throw DonneeIncoherente(recompense, "stock"),
                recompense.Statut ?? throw DonneeIncoherente(recompense, "statut"));
        }

        // Le repository ne renvoie que les Individuelles ayant une entrée pour cet enfant.
        var etat = recompense.ParEnfant?.SingleOrDefault(e => e.EnfantId == enfantId)
                   ?? throw DonneeIncoherente(recompense, "parEnfant");
        return new RecompenseVisible(recompense.Id, recompense.Titre, recompense.TypeRecompense,
            etat.PrixActuel, etat.Stock, etat.Statut);
    }

    // Un document qui ne respecte pas le schéma de la page 6 est une erreur de données, pas un cas métier.
    private static InvalidOperationException DonneeIncoherente(Recompense recompense, string champ)
        => new($"Récompense {recompense.Id} : champ « {champ} » absent ou incohérent avec son type.");
}
