using Infrastructure;

namespace Api.Demarrage;

/// <summary>
/// Crée les index MongoDB au démarrage de l'API (index unique sur utilisateurs.pseudo).
/// StartAsync est attendu avant que l'API accepte des requêtes : l'index existe donc dès la première.
/// Si la base est injoignable, on écrit l'erreur dans les logs SANS empêcher le démarrage
/// (les requêtes renverront 500, comme pour toute panne de la base, voir P-01).
/// </summary>
public class CreationIndexMongo : IHostedService
{
    private readonly MongoDbContext _contexte;
    private readonly ILogger<CreationIndexMongo> _logger;

    public CreationIndexMongo(MongoDbContext contexte, ILogger<CreationIndexMongo> logger)
    {
        _contexte = contexte;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken annulation)
    {
        try
        {
            await _contexte.CreerIndexAsync(annulation);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogError(e, "Impossible de créer les index MongoDB au démarrage.");
        }
    }

    public Task StopAsync(CancellationToken annulation) => Task.CompletedTask;
}
