using Api.Dtos;
using Api.Identite;
using Api.Validation;
using Application.Recompenses;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("recompense")]
public class RecompensesController : ControllerBase
{
    private readonly ServiceRecompenses _service;
    private readonly ServiceBaissePrix _baissePrix;

    public RecompensesController(ServiceRecompenses service, ServiceBaissePrix baissePrix)
    {
        _service = service;
        _baissePrix = baissePrix;
    }

    [HttpGet]
    public async Task<IActionResult> ListerRecompensesDisponibles()
    {
        // 1. Validation du format, avant tout accès à la base (400, page 5)
        var enfantId = Appelant.EnfantId(HttpContext);
        if (!Identifiant.EstValide(enfantId))
            return Problem(statusCode: 400, title: "Identifiant d'enfant manquant ou invalide (en-tête X-Enfant-Id).");

        // 2. Le cas d'usage choisit l'état propre à l'enfant ; 3. traduction en DTO
        var recompenses = await _service.ListerPourEnfant(enfantId);
        return Ok(recompenses.Select(RecompenseResumeDto.Depuis));
    }

    [HttpPost("{id}/acheter")]
    public async Task<IActionResult> Acheter(string id)
    {
        // 1. Validation du format, avant tout accès à la base (400, page 5)
        var enfantId = Appelant.EnfantId(HttpContext);
        if (!Identifiant.EstValide(enfantId))
            return Problem(statusCode: 400, title: "Identifiant d'enfant manquant ou invalide (en-tête X-Enfant-Id).");
        if (!Identifiant.EstValide(id))
            return Problem(statusCode: 400, title: "Identifiant de récompense invalide.");

        // 2. Le cas d'usage applique la règle métier (débit, réservation, remboursement si échec)
        var resultat = await _service.Acheter(id, enfantId);

        // 3. Traduction du résultat métier en réponse HTTP (codes et messages de la page 5)
        if (resultat.Achat is not null)
            return Ok(new AchatEffectueDto(resultat.Achat.Id, resultat.Achat.Statut, resultat.Achat.PrixPaye,
                resultat.SoldeEnfant!.Value, resultat.StockRestant!.Value));

        return resultat.Erreur switch
        {
            ErreurAchat.RecompenseIntrouvable => Problem(statusCode: 404, title: "Récompense introuvable"),
            ErreurAchat.RecompenseIndisponible => Problem(statusCode: 422, title: "Récompense indisponible"),
            ErreurAchat.SoldeInsuffisant => Problem(statusCode: 422, title: "Solde insuffisant pour cet achat."),
            ErreurAchat.RuptureDeStock => Problem(statusCode: 422, title: "Cette récompense est en rupture de stock pour la période actuelle."),
            ErreurAchat.EnCoursDAchatParUnAutre => Problem(statusCode: 409, title: "Cette récompense est déjà en cours d'achat par un autre enfant, réessayez plus tard."),
            ErreurAchat.AchatDejaEnAttente => Problem(statusCode: 409, title: "Un achat de cette récompense est déjà en attente de validation."),
            _ => throw new InvalidOperationException("Résultat d'achat sans achat ni erreur."),
        };
    }

    // Routine de baisse de prix par inactivité, déclenchée à la demande (la tâche de fond quotidienne
    // appelle le même cas d'usage). Rôle Parent requis avec l'authentification (FR403-773).
    [HttpPost("baisse-inactivite")]
    public async Task<IActionResult> AppliquerBaisseInactivite()
    {
        var baisses = await _baissePrix.Appliquer(DateTime.UtcNow);
        return Ok(baisses.Select(BaisseAppliqueeDto.Depuis));
    }
}
