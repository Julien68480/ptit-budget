using Api.Dtos;
using Api.Identite;
using Application.Taches;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("tache")]
public class TachesController : ControllerBase
{
    private readonly ServiceTaches _service;

    public TachesController(ServiceTaches service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> ListerTaches()
    {
        var enfantId = Appelant.EnfantId(HttpContext);
        var taches = await _service.ListerPourEnfant(enfantId!);
        return Ok(taches.Select(TacheResumeDto.Depuis));
    }

    [HttpPost("{id}/declarer")]
    public IActionResult Declarer(string id)
    {
        return Ok();
    }
}