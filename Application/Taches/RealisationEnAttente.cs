namespace Application.Taches;

// Une réalisation en attente, telle que la voit le parent : ce n'est ni une Tache ni une
// Realisation, mais un mélange des deux (+ le prénom de l'enfant). D'où un type dédié.
public record RealisationEnAttente(
    string Id,              // id de la réalisation (celui que le parent enverra à « valider »)
    string Titre,           // titre de la tâche
    string EnfantId,
    string EnfantPrenom,
    DateTime DateDeclaration);
