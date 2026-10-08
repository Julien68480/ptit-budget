namespace Domain;

public static class ServicePrixRecompense
{
    public static int HaussePrix(int prixActuel, int tauxAugmentation, int prixMax)
    {
        if (prixActuel + tauxAugmentation > prixMax)
        {
            return prixMax;   
        }
        return prixActuel + tauxAugmentation;
    }

    // Une récompense (ou l'entrée d'un enfant) est inactive si elle n'a jamais été achetée,
    // ou si son dernier achat date d'au moins delaiInactiviteJours (frontière incluse).
    // « maintenant » est passé en paramètre (et non DateTime.UtcNow) : la règle reste une fonction pure.
    public static bool EstInactive(DateTime? dernierAchat, int delaiInactiviteJours, DateTime maintenant)
    {
        if (dernierAchat is null)
        {
            return true;
        }
        return maintenant - dernierAchat.Value >= TimeSpan.FromDays(delaiInactiviteJours);
    }

    public static int BaissePrix(int prixActuel, int tauxDiminution, int prixMin)
    {
        if(prixActuel - tauxDiminution < prixMin)
        {
            return prixMin;
        }
        return prixActuel - tauxDiminution;
    }
}