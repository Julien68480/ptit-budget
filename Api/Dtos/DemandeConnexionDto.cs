using System.ComponentModel.DataAnnotations;

namespace Api.Dtos;

// Body de POST /auth/login. [Required] refuse aussi une chaîne vide ou faite d'espaces :
// [ApiController] renvoie alors 400 ProblemDetails avant même d'entrer dans le controller.
public record DemandeConnexionDto([Required] string? Pseudo, [Required] string? Mdp);
