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

    public RecompensesController(ServiceRecompenses service)
    {
        _service = service;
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
    public IActionResult Acheter(string id)
    {
        return Ok();
    }
}
