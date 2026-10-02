using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("recompense")]
public class RecompensesController : ControllerBase
{
    [HttpGet]
    public IActionResult ListerRecompensesDisponibles()
    {
        return Ok();
    }

    [HttpPost("{id}/acheter")]
    public IActionResult Acheter(string id)
    {
        return Ok();
    }
}
