using Api.Dtos;
using Api.Requetes;
using Api.Validation;
using Application.Taches;
using Domain.Entites;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("realisation")]
[Authorize(Roles = "Parent")]   // toutes les routes de ce controller sont côté parent
public class RealisationsController : ControllerBase
{
    private readonly ServiceRealisations _service;

    public RealisationsController(ServiceRealisations service)
    {
        _service = service;
    }

    [HttpGet("en-attente")]
    public async Task<IActionResult> ListerRealisationsEnAttente()
    {
        var realisations = await _service.ListerEnAttente();
        return Ok(realisations.Select(RealisationEnAttenteDto.Depuis));
    }

    [HttpPost("{id}/valider")]
    public async Task<IActionResult> Valider(string id, ValidationRealisationRequete? requete)
    {
        // 1. Validation du format, avant tout accès à la base (400, page 5)
        if (!Identifiant.EstValide(id))
            return Problem(statusCode: 400, title: "Identifiant de réalisation invalide.");
        var bonus = requete?.Bonus ?? 0;   // body ou bonus absent = 0
        if (bonus < 0)
            return Problem(statusCode: 400, title: "Le bonus doit être un entier positif ou nul.");
        if (bonus > Realisation.BonusMax)
            return Problem(statusCode: 400, title: $"Le bonus ne peut pas dépasser {Realisation.BonusMax} points.");

        // 2. Le cas d'usage applique la règle métier (tâche d'abord, crédit ensuite)
        var resultat = await _service.Valider(id, bonus);

        // 3. Traduction du résultat métier en réponse HTTP (codes et messages de la page 5)
        if (resultat.Realisation is not null)
            return Ok(new RealisationValideeDto(resultat.Realisation.Id, resultat.Realisation.Statut, resultat.SoldeEnfant!.Value));

        return resultat.Erreur switch
        {
            ErreurRealisation.RealisationIntrouvable => Problem(statusCode: 404, title: "Réalisation introuvable"),
            ErreurRealisation.DejaTraitee => Problem(statusCode: 409, title: "Réalisation déjà validée ou refusée"),
            ErreurRealisation.SoldeMaximalAtteint => Problem(statusCode: 422, title: "Le solde de l'enfant dépasserait le maximum autorisé."),
            _ => throw new InvalidOperationException("Résultat de validation sans réalisation ni erreur."),
        };
    }

    [HttpPost("{id}/refuser")]
    public async Task<IActionResult> Refuser(string id)
    {
        // 1. Validation du format, avant tout accès à la base (400, page 5)
        if (!Identifiant.EstValide(id))
            return Problem(statusCode: 400, title: "Identifiant de réalisation invalide.");

        // 2. Le cas d'usage applique la règle métier (statut, compteur, retour à Disponible)
        var resultat = await _service.Refuser(id);

        // 3. Traduction du résultat métier en réponse HTTP (codes et messages de la page 5)
        if (resultat.Realisation is not null)
            return Ok(new RealisationRefuseeDto(resultat.Realisation.Id, resultat.Realisation.Statut));

        return resultat.Erreur switch
        {
            ErreurRealisation.RealisationIntrouvable => Problem(statusCode: 404, title: "Réalisation introuvable"),
            ErreurRealisation.DejaTraitee => Problem(statusCode: 409, title: "Réalisation déjà validée ou refusée"),
            _ => throw new InvalidOperationException("Résultat de refus sans réalisation ni erreur."),
        };
    }
}