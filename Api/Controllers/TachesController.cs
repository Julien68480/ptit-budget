using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("tache")]
public class TachesController : ControllerBase
{
    [HttpGet]
    public IActionResult ListerTaches()
    {
        return Ok();
    }

    [HttpPost("{id}/declarer")]
    public IActionResult Declarer(string id)
    {
        return Ok();
    }
}