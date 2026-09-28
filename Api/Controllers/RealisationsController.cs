using Microsoft.AspNetCore.Mvc;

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