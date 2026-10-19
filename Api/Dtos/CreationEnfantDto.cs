using System.ComponentModel.DataAnnotations;

namespace Api.Dtos;

// Body de POST /enfant. Volontairement SANS role ni solde : un champ que le client n'a pas le droit
// de choisir n'a nulle part où atterrir (protection contre l'assignation de masse, test N-03).
// [Required] refuse aussi une chaîne vide ou faite d'espaces (400 automatique).
public record CreationEnfantDto([Required] string? Pseudo, [Required] string? Mdp, [Required] string? Nom, [Required] string? Prenom);
