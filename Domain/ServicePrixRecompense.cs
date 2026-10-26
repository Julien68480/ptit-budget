namespace Domain;

public static class ServicePrixRecompense
{
    // Calcul en long (64 bits) : prixActuel + tauxAugmentation peut dépasser int.MaxValue
    // et « déborder » en négatif ; en long, impossible avec deux int. Le résultat, plafonné
    // à prixMax (un int), tient sans risque dans un int.
    public static int HaussePrix(int prixActuel, int tauxAugmentation, int prixMax)
    {
        long nouveauPrix = (long)prixActuel + tauxAugmentation;
        if (nouveauPrix > prixMax)
        {
            return prixMax;
        }
        return (int)nouveauPrix;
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

    // Même précaution que HaussePrix : la soustraction est faite en long.
    public static int BaissePrix(int prixActuel, int tauxDiminution, int prixMin)
    {
        long nouveauPrix = (long)prixActuel - tauxDiminution;
        if (nouveauPrix < prixMin)
        {
            return prixMin;
        }
        return (int)nouveauPrix;
    }
}