using Api.Dtos;
using Application.Recompenses;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("achat")]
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
    public IActionResult Valider(string id)
    {
        return Ok();
    }

    [HttpPost("{id}/refuser")]
    public IActionResult Refuser(string id)
    {
        return Ok();
    }
}
