namespace Application.Recompenses;

// Un achat en attente de délivrance, tel que le voit le parent : un mélange de la Recompense,
// de l'Achat et du prénom de l'enfant. D'où un type dédié (comme RealisationEnAttente).
public record AchatEnAttente(
    string Id,              // id de l'achat (celui que le parent enverra à « valider » / « refuser »)
    string Titre,           // titre de la récompense
    string EnfantId,
    string EnfantPrenom,
    int PrixPaye,           // prix figé au moment de l'achat
    DateTime DateAchat);
