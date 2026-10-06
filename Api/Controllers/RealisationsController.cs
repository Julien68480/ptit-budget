using Api.Dtos;
using Api.Requetes;
using Application.Taches;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("realisation")]
public class RealisationsController : ControllerBase
{
    private readonly ServiceRealisations _service;

    public RealisationsController(ServiceRealisations service)
    {
        _service = service;
    }

    [HttpGet("en-attente")]
    public async Task<IActionResult> ListerRealisationsEnAttente()
    {
        var realisations = await _service.ListerEnAttente();
        return Ok(realisations.Select(RealisationEnAttenteDto.Depuis));
    }

    [HttpPost("{id}/valider")]
    public IActionResult Valider(string id, ValidationRealisationRequete? requete)
    {
        return Ok();
    }

    [HttpPost("{id}/refuser")]
    public IActionResult Refuser(string id)
    {
        return Ok();
    }
}