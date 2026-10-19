using Api.Dtos;
using Application.Comptes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("enfant")]
[Authorize(Roles = "Parent")]   // seul un parent crée des comptes
public class EnfantsController : ControllerBase
{
    private readonly ServiceComptes _service;

    public EnfantsController(ServiceComptes service)
    {
        _service = service;
    }

    // Ne jamais logger le body : il contient le mot de passe.
    [HttpPost]
    public async Task<IActionResult> Creer(CreationEnfantDto demande)
    {
        // Champs non vides : garantis par [Required] (sinon 400 automatique)
        var resultat = await _service.CreerEnfant(demande.Pseudo!, demande.Mdp!, demande.Nom!, demande.Prenom!);

        return resultat.Erreur switch
        {
            null => StatusCode(StatusCodes.Status201Created, EnfantCreeDto.Depuis(resultat.Enfant!)),
            ErreurCreationEnfant.PseudoInvalide => Problem(statusCode: 400,
                title: "Pseudo invalide : 3 à 20 caractères, lettres sans accent, chiffres, « _ » ou « - »"),
            ErreurCreationEnfant.MotDePasseInvalide => Problem(statusCode: 400,
                title: "Mot de passe invalide : 8 caractères minimum, 72 octets maximum"),
            ErreurCreationEnfant.PseudoDejaPris => Problem(statusCode: 409, title: "Ce pseudo est déjà utilisé"),
            _ => throw new InvalidOperationException($"Erreur non traduite : {resultat.Erreur}"),
        };
    }
}
