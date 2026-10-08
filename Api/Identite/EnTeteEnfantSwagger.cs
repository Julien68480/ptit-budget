using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Api.Identite;

/// <summary>
/// PROVISOIRE (à supprimer avec l'authentification, FR403-773) :
/// ajoute dans Swagger un champ "X-Enfant-Id" sur les routes côté enfant,
/// pour pouvoir les tester à la main. Ne change rien au fonctionnement de l'API :
/// c'est uniquement la description affichée par Swagger.
/// </summary>
public class EnTeteEnfantSwagger : IOperationFilter
{
    // Actions qui identifient l'enfant via Appelant (les autres actions de ces controllers, comme
    // la routine de baisse de prix, sont côté parent et n'ont pas besoin du champ).
    private static readonly HashSet<string> ActionsEnfant = new()
    {
        "ListerTaches", "Declarer", "ListerRecompensesDisponibles", "Acheter",
    };

    // Appelée par Swagger pour chaque route, au moment où il génère sa description.
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var action = context.ApiDescription.ActionDescriptor.RouteValues["action"];
        if (action is null || !ActionsEnfant.Contains(action))
            return;

        operation.Parameters ??= new List<OpenApiParameter>();
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "X-Enfant-Id",
            In = ParameterLocation.Header,   // un champ d'en-tête, pas d'URL ni de body
            Required = false,                // pour pouvoir tester le 400 en le laissant vide
            Description = "Provisoire : id de l'enfant appelant (ex. Arya 6700000000000000000000a1)",
            Schema = new OpenApiSchema { Type = "string" },
        });
    }
}
