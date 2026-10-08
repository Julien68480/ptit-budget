using Domain;

namespace Application.Recompenses;

// Une récompense telle que la voit UN enfant : pour une Individuelle, prix, stock et statut
// sont ceux de son entrée parEnfant ; pour une Commune, ceux de la racine (partagés).
public record RecompenseVisible(
    string Id,
    string Titre,
    TypeRecompense TypeRecompense,
    int PrixActuel,
    int Stock,
    StatutRecompense Statut);
