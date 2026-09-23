using Domain;

namespace Domain.Tests;

public class RecompenseTests
{
    // ==AUGMENTATION PRIX==

    [Fact]
    public void HaussePrix_SansDepasserPrixMax_AjouteLeTauxAuPrixActuel()
    {
        // Arrange
        int prixActuel = 18;
        int tauxAugmentation = 5;
        int prixMax = 30;

        // Act
        int resultat = ServicePrixRecompense.HaussePrix(prixActuel, tauxAugmentation, prixMax);

        // Assert
        Assert.Equal(23, resultat);
    }

    [Fact]
    public void HaussePrix_DepasserPrixMax_AjusteAuPrixMax()
    {
        // Arrange
        int prixActuel = 18;
        int tauxAugmentation = 5;
        int prixMax = 20;

        // Act
        int resultat = ServicePrixRecompense.HaussePrix(prixActuel, tauxAugmentation, prixMax);

        // Assert
        Assert.Equal(20, resultat);
    }
    
    [Fact]
    public void HaussePrix_EgalPrixMax_AjouteLeTauxAuPrixActuel()
    {
        // Arrange
        int prixActuel = 15;
        int tauxAugmentation = 5;
        int prixMax = 20;

        // Act
        int resultat = ServicePrixRecompense.HaussePrix(prixActuel, tauxAugmentation, prixMax);

        // Assert
        Assert.Equal(20, resultat);
    }


    // ==BAISSE PRIX==
    [Fact]
    public void BaissePrix_SansDepasserPrixMin_DeduireLeTauxAuPrixActuel()
    {
        // Arrange
        int prixActuel = 35;
        int tauxDiminution = 5;
        int prixMin = 20;

        // Act
        int resultat = ServicePrixRecompense.BaissePrix(prixActuel, tauxDiminution, prixMin);

        // Assert
        Assert.Equal(30, resultat);
    }

    [Fact]
    public void BaissePrix_DepasserPrixMin_AjusteAuPrixMin()
    {
        // Arrange
        int prixActuel = 35;
        int tauxDiminution = 15;
        int prixMin = 25;

        // Act
        int resultat = ServicePrixRecompense.BaissePrix(prixActuel, tauxDiminution, prixMin);

        // Assert
        Assert.Equal(25, resultat);
    }

    [Fact]
    public void BaissePrix_EgalPrixMin_DeduireLeTauxAuPrixActuel()
    {
        // Arrange
        int prixActuel = 15;
        int tauxDiminution = 5;
        int prixMin = 10;

        // Act
        int resultat = ServicePrixRecompense.BaissePrix(prixActuel, tauxDiminution, prixMin);

        // Assert
        Assert.Equal(10, resultat);
    }
}