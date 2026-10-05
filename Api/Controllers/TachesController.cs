using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("tache")]
public class TachesController : ControllerBase
{
    [HttpGet]
    public IActionResult ListerTaches()
    {
        // TDD « fake it » : le minimum pour faire passer G-01. G-02 forcera la vraie lecture en base.
        return Ok(new List<object>());
    }

    [HttpPost("{id}/declarer")]
    public IActionResult Declarer(string id)
    {
        return Ok();
    }
}