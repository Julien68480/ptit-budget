using Api.Dtos;
using Api.Identite;
using Api.Validation;
using Application.Taches;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("tache")]
public class TachesController : ControllerBase
{
    private readonly ServiceTaches _service;

    public TachesController(ServiceTaches service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> ListerTaches()
    {
        var enfantId = Appelant.EnfantId(HttpContext);
        if (!Identifiant.EstValide(enfantId))
            return Problem(statusCode: 400, title: "Identifiant d'enfant manquant ou invalide (en-tête X-Enfant-Id).");

        var taches = await _service.ListerPourEnfant(enfantId);
        return Ok(taches.Select(TacheResumeDto.Depuis));
    }

    [HttpPost("{id}/declarer")]
    public async Task<IActionResult> Declarer(string id)
    {
        // 1. Validation du format, avant tout accès à la base (400, page 5)
        var enfantId = Appelant.EnfantId(HttpContext);
        if (!Identifiant.EstValide(enfantId))
            return Problem(statusCode: 400, title: "Identifiant d'enfant manquant ou invalide (en-tête X-Enfant-Id).");
        if (!Identifiant.EstValide(id))
            return Problem(statusCode: 400, title: "Identifiant de tâche invalide.");

        // 2. Le cas d'usage applique la règle métier
        var resultat = await _service.Declarer(id, enfantId);

        // 3. Traduction du résultat métier en réponse HTTP (codes et messages de la page 5)
        if (resultat.Realisation is not null)
            return Ok(new RealisationDeclareeDto(resultat.Realisation.Id, resultat.Realisation.Statut));

        return resultat.Erreur switch
        {
            ErreurDeclaration.TacheIntrouvable => Problem(statusCode: 404, title: "Tâche introuvable"),
            ErreurDeclaration.TacheIndisponible => Problem(statusCode: 422, title: "Tâche indisponible pour le moment"),
            ErreurDeclaration.LimiteAtteinte => Problem(statusCode: 422, title: "Limite déjà atteinte"),
            ErreurDeclaration.CommuneDejaDeclaree => Problem(statusCode: 409, title: "Cette tâche commune a déjà été déclarée réalisée"),
            _ => throw new InvalidOperationException("Résultat de déclaration sans réalisation ni erreur."),
        };
    }
}