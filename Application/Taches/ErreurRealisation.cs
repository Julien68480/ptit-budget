namespace Application.Taches;

// Les raisons métier possibles d'un échec de traitement d'une réalisation par le parent
// (valider ou refuser), traduites en codes HTTP par l'Api.
public enum ErreurRealisation
{
    RealisationIntrouvable,   // aucune tâche ne contient cette réalisation
    DejaTraitee,              // réalisation déjà Validee ou Refusee
    SoldeMaximalAtteint,      // le crédit ferait dépasser int.MaxValue au solde (grands montants)
}
