using Api.Dtos;
using Api.Identite;
using Api.Validation;
using Application.Taches;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("tache")]
[Authorize(Roles = "Enfant")]   // toutes les routes de ce controller sont côté enfant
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
        var enfantId = Appelant.Id(HttpContext);   // lu dans le token, jamais dans la requête

        var taches = await _service.ListerPourEnfant(enfantId);
        return Ok(taches.Select(TacheResumeDto.Depuis));
    }

    [HttpPost("{id}/declarer")]
    public async Task<IActionResult> Declarer(string id,
        [FromHeader(Name = CleIdempotence.EnTete)] string? cleIdempotence)
    {
        // 1. Identité lue dans le token, puis format de l'id vérifié avant tout accès à la base (400, page 5)
        var enfantId = Appelant.Id(HttpContext);
        if (!Identifiant.EstValide(id))
            return Problem(statusCode: 400, title: "Identifiant de tâche invalide.");
        // Clé facultative (déclarations mises en file hors ligne par l'application) : vérifiée si présente.
        if (cleIdempotence is not null && !CleIdempotence.EstValide(cleIdempotence))
            return Problem(statusCode: 400, title: "Clé d'idempotence invalide.");

        // 2. Le cas d'usage applique la règle métier
        var resultat = await _service.Declarer(id, enfantId, cleIdempotence);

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