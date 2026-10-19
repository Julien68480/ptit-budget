using Api.Dtos;
using Api.Validation;
using Application.Recompenses;
using Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("achat")]
[Authorize(Roles = "Parent")]   // toutes les routes de ce controller sont côté parent
public class AchatsController : ControllerBase
{
    private readonly ServiceAchats _service;

    public AchatsController(ServiceAchats service)
    {
        _service = service;
    }

    [HttpGet("en-attente")]
    public async Task<IActionResult> ListerAchatsEnAttente()
    {
        var achats = await _service.ListerEnAttente();
        return Ok(achats.Select(AchatEnAttenteDto.Depuis));
    }

    [HttpPost("{id}/valider")]
    public async Task<IActionResult> Valider(string id)
    {
        // 1. Validation du format, avant tout accès à la base (400, page 5)
        if (!Identifiant.EstValide(id))
            return Problem(statusCode: 400, title: "Identifiant d'achat invalide.");

        // 2. Le cas d'usage applique la règle métier (hausse du prix, déverrouillage)
        var resultat = await _service.Valider(id);

        // 3. Traduction du résultat métier en réponse HTTP (codes et messages de la page 5)
        if (resultat.AchatId is not null)
            return Ok(new AchatValideDto(resultat.AchatId, StatutAchat.Validee, resultat.NouveauPrix!.Value));

        return resultat.Erreur switch
        {
            ErreurAchatParent.AchatIntrouvable => Problem(statusCode: 404, title: "Achat introuvable"),
            ErreurAchatParent.DejaTraite => Problem(statusCode: 409, title: "Achat déjà validé ou refusé"),
            _ => throw new InvalidOperationException("Résultat de validation d'achat sans achat ni erreur."),
        };
    }

    [HttpPost("{id}/refuser")]
    public async Task<IActionResult> Refuser(string id)
    {
        // 1. Validation du format, avant tout accès à la base (400, page 5)
        if (!Identifiant.EstValide(id))
            return Problem(statusCode: 400, title: "Identifiant d'achat invalide.");

        // 2. Le cas d'usage applique la règle métier (récompense d'abord, remboursement ensuite)
        var resultat = await _service.Refuser(id);

        // 3. Traduction du résultat métier en réponse HTTP (codes et messages de la page 5)
        if (resultat.AchatId is not null)
            return Ok(new AchatRefuseDto(resultat.AchatId, StatutAchat.Refusee,
                resultat.SoldeEnfant!.Value, resultat.StockRestant!.Value));

        return resultat.Erreur switch
        {
            ErreurAchatParent.AchatIntrouvable => Problem(statusCode: 404, title: "Achat introuvable"),
            ErreurAchatParent.DejaTraite => Problem(statusCode: 409, title: "Achat déjà validé ou refusé"),
            _ => throw new InvalidOperationException("Résultat de refus d'achat sans achat ni erreur."),
        };
    }
}
