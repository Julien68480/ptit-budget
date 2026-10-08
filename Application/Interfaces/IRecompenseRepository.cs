using Domain.Entites;

namespace Application.Interfaces;

public interface IRecompenseRepository
{
    // Récompenses visibles par cet enfant (toutes les Communes + les Individuelles ayant une entrée
    // pour lui dans parEnfant), SANS leur historique d'achats : projection faite côté MongoDB.
    Task<List<Recompense>> ListerVisiblesSansHistorique(string enfantId);
}
