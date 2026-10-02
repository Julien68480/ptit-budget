using Microsoft.AspNetCore.Mvc;
using Api.Requetes;

namespace Api.Controllers;

[ApiController]
[Route("realisation")]
public class RealisationsController : ControllerBase
{
    [HttpGet("en-attente")]
    public IActionResult ListerRealisationsEnAttente()
    {
        return Ok();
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