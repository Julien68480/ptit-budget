using Api.Dtos;
using Application.Connexion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    private readonly ServiceConnexion _service;

    public AuthController(ServiceConnexion service)
    {
        _service = service;
    }

    // Seule route accessible sans token : c'est elle qui le fournit.
    // Ne jamais logger le body (mot de passe) ni le token renvoyé.
    [AllowAnonymous]
    [EnableRateLimiting("login")]   // 5 essais par minute et par IP (Program.cs), puis 429
    [HttpPost("login")]
    public async Task<IActionResult> SeConnecter(DemandeConnexionDto demande)
    {
        // Pseudo et Mdp non vides : garantis par [Required] (sinon 400 automatique)
        var resultat = await _service.SeConnecter(demande.Pseudo!, demande.Mdp!);

        // Même réponse que le pseudo soit inconnu ou le mot de passe faux (page 5)
        if (resultat is null)
            return Problem(statusCode: 401, title: "Pseudo ou mot de passe incorrect");

        return Ok(ConnexionDto.Depuis(resultat));
    }
}
