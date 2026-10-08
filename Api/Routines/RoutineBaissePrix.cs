using Application.Recompenses;

namespace Api.Routines;

/// <summary>
/// Tâche de fond quotidienne (page 6 : « routine batch quotidienne d'inactivité ») : toutes les 24 h,
/// appelle le même cas d'usage que la route POST /recompense/baisse-inactivite.
/// Non enregistrée en environnement Testing (voir Program.cs).
/// </summary>
public class RoutineBaissePrix : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<RoutineBaissePrix> _logger;

    public RoutineBaissePrix(IServiceScopeFactory scopes, ILogger<RoutineBaissePrix> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken arret)
    {
        // Premier passage 24 h après le démarrage, puis toutes les 24 h.
        using var minuteur = new PeriodicTimer(TimeSpan.FromDays(1));
        while (await minuteur.WaitForNextTickAsync(arret))
        {
            try
            {
                // Une tâche de fond vit tout le temps de l'application : elle crée un scope à chaque passage
                // pour obtenir le service (enregistré en Scoped, comme les repositories).
                using var scope = _scopes.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ServiceBaissePrix>();
                var baisses = await service.Appliquer(DateTime.UtcNow);
                _logger.LogInformation("Routine de baisse de prix : {Nombre} baisse(s) appliquée(s).", baisses.Count);
            }
            catch (Exception erreur) when (erreur is not OperationCanceledException)
            {
                // Un échec ponctuel (ex. Mongo indisponible) ne doit pas arrêter la routine des jours suivants.
                _logger.LogError(erreur, "Échec de la routine de baisse de prix.");
            }
        }
    }
}
