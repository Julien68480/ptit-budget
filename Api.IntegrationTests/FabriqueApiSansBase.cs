namespace Api.IntegrationTests;

/// <summary>
/// La même API, mais branchée sur une base MongoDB injoignable : simule une panne de la base
/// sans toucher à Docker. Rien n'écoute sur le port 1 (connexion refusée tout de suite), et le délai
/// de sélection du serveur passe de 30 s (valeur par défaut du driver) à 0,5 s pour un test rapide.
/// Le nom de base finit par « _test » : le garde-fou de FabriqueApi s'applique toujours.
/// </summary>
public class FabriqueApiSansBase : FabriqueApi
{
    protected override string UriMongo =>
        "mongodb://localhost:1/ptitbudget_test?serverSelectionTimeoutMS=500&connectTimeoutMS=500";
}
