namespace Api.IntegrationTests;

/// <summary>
/// La même API, avec une limite de tentatives de login basse (3 par minute) pour tester les 429
/// sans attendre ni multiplier les requêtes. Le limiteur garde son compteur en mémoire, dans l'API :
/// chaque test crée SA fabrique, pour partir d'un compteur à zéro.
/// </summary>
public class FabriqueApiLoginLimite : FabriqueApi
{
    public const int Limite = 3;

    protected override int EssaisLoginParMinute => Limite;
}
