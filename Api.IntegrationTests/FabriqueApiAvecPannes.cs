using Application.Interfaces;
using Infrastructure.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests;

/// <summary>
/// La même API, sur la vraie base de test, mais dont les repositories des enfants et des récompenses
/// sont enveloppés dans un « injecteur de panne » : chaque test choisit quelle écriture tombe en panne
/// (Pannes), pour simuler une coupure ENTRE les deux écritures d'une opération sur deux documents
/// (la première a réussi, la seconde échoue). Toutes les autres opérations passent par les vrais
/// repositories, sans aucun changement.
/// </summary>
public class FabriqueApiAvecPannes : FabriqueApi
{
    // Une seule instance, partagée par l'API et les tests (singleton) : le test l'arme, l'API la consulte.
    public InjecteurPannes Pannes { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        // ConfigureTestServices passe APRÈS Program.cs : ces enregistrements remplacent ceux de l'Infrastructure.
        builder.ConfigureTestServices(services =>
        {
            services.AddScoped<EnfantRepository>();
            services.AddScoped<RecompenseRepository>();
            services.AddScoped<IEnfantRepository>(sp =>
                new EnfantRepositoryAvecPanne(sp.GetRequiredService<EnfantRepository>(), Pannes));
            services.AddScoped<IRecompenseRepository>(sp =>
                new RecompenseRepositoryAvecPanne(sp.GetRequiredService<RecompenseRepository>(), Pannes));
        });
    }
}

/// <summary>
/// Les écritures que l'on peut faire tomber en panne. Toutes désarmées par défaut.
/// </summary>
public class InjecteurPannes
{
    public bool PanneAuCredit { get; set; }        // IEnfantRepository.CrediterSolde
    public bool PanneALaReservation { get; set; }  // IRecompenseRepository.TenterReserver

    public void ToutDesarmer()
    {
        PanneAuCredit = false;
        PanneALaReservation = false;
    }

    // L'exception d'une coupure réseau : la base n'a PAS reçu l'écriture.
    public static TimeoutException Panne(string ecriture)
        => new($"Panne simulée : la base ne répond plus pendant « {ecriture} ».");
}

// Repository des enfants : délègue tout au vrai, sauf le crédit quand la panne est armée.
public class EnfantRepositoryAvecPanne : IEnfantRepository
{
    private readonly IEnfantRepository _vrai;
    private readonly InjecteurPannes _pannes;

    public EnfantRepositoryAvecPanne(IEnfantRepository vrai, InjecteurPannes pannes)
    {
        _vrai = vrai;
        _pannes = pannes;
    }

    public Task<Domain.Entites.Enfant?> ObtenirParId(string id) => _vrai.ObtenirParId(id);
    public Task<bool> TenterCreer(Domain.Entites.Enfant enfant) => _vrai.TenterCreer(enfant);
    public Task<int?> TenterDebiterSolde(string enfantId, int montant) => _vrai.TenterDebiterSolde(enfantId, montant);

    public Task<int?> CrediterSolde(string enfantId, int montant)
        => _pannes.PanneAuCredit ? throw InjecteurPannes.Panne("crédit du solde") : _vrai.CrediterSolde(enfantId, montant);
}

// Repository des récompenses : délègue tout au vrai, sauf la réservation quand la panne est armée.
public class RecompenseRepositoryAvecPanne : IRecompenseRepository
{
    private readonly IRecompenseRepository _vrai;
    private readonly InjecteurPannes _pannes;

    public RecompenseRepositoryAvecPanne(IRecompenseRepository vrai, InjecteurPannes pannes)
    {
        _vrai = vrai;
        _pannes = pannes;
    }

    public Task<List<Domain.Entites.Recompense>> ListerVisiblesSansHistorique(string enfantId) => _vrai.ListerVisiblesSansHistorique(enfantId);
    public Task<Domain.Entites.Recompense?> ObtenirSansHistorique(string recompenseId) => _vrai.ObtenirSansHistorique(recompenseId);
    public Task<List<Application.Recompenses.AchatEnAttente>> ListerAchatsEnAttente() => _vrai.ListerAchatsEnAttente();
    public Task<Domain.Entites.Recompense?> ObtenirAvecAchat(string achatId) => _vrai.ObtenirAvecAchat(achatId);
    public Task<bool> TenterValiderAchat(string recompenseId, string achatId, Domain.TypeRecompense type, string enfantId, int nouveauPrix)
        => _vrai.TenterValiderAchat(recompenseId, achatId, type, enfantId, nouveauPrix);
    public Task<int?> TenterRefuserAchat(string recompenseId, string achatId, Domain.TypeRecompense type, string enfantId)
        => _vrai.TenterRefuserAchat(recompenseId, achatId, type, enfantId);
    public Task<bool> AnnulerRefusAchat(string recompenseId, string achatId, Domain.TypeRecompense type, string enfantId)
        => _vrai.AnnulerRefusAchat(recompenseId, achatId, type, enfantId);
    public Task<List<Domain.Entites.Recompense>> ListerPourBaisse() => _vrai.ListerPourBaisse();
    public Task<bool> TenterBaisserPrix(string recompenseId, string? enfantId, int ancienPrix, int nouveauPrix)
        => _vrai.TenterBaisserPrix(recompenseId, enfantId, ancienPrix, nouveauPrix);

    public Task<Application.Recompenses.AchatReserve?> TenterReserver(string recompenseId, Domain.TypeRecompense type, string enfantId, int prix)
        => _pannes.PanneALaReservation ? throw InjecteurPannes.Panne("réservation de la récompense") : _vrai.TenterReserver(recompenseId, type, enfantId, prix);
}
