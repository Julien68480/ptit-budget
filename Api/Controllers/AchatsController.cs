using Microsoft.AspNetCore.Mvc;
namespace Api.Controllers;

[ApiController]
[Route("achat/en-attente")]
public class AchatsController : ControllerBase
{
    [HttpGet]
    public IActionResult Lister()
    {
        return Ok();
    }

}