using Microsoft.AspNetCore.Mvc;
namespace Api.Controllers;

[ApiController]
[Route("recompense")]
public class RecompensesController : ControllerBase
{
    [HttpGet]
    public IActionResult Lister()
    {
        return Ok();
    }

}