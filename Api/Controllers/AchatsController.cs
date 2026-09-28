using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("achat")]
public class AchatsController : ControllerBase
{
    [HttpGet("en-attente")]
    public IActionResult ListerAchatsEnAttente()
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
