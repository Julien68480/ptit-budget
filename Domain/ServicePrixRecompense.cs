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

    public static int BaissePrix(int prixActuel, int tauxDiminution, int prixMin)
    {
        if(prixActuel - tauxDiminution < prixMin)
        {
            return prixMin;
        }
        return prixActuel - tauxDiminution;
    }
}