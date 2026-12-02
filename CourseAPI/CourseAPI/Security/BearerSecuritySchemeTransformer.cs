using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CourseAPI.Security
{
    // Endrer OpenAPI-dokumentet før det sendes ut, slik at Swagger vet at API-et bruker JWT.
    // Resultatet er en Authorize-knapp i Swagger UI der man kan lime inn tokenet fra login.
    public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
    {
        private const string SchemeName = "Bearer";

        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            // Components og SecuritySchemes finnes ikke alltid fra før, så de opprettes ved behov
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

            // Beskriver HVORDAN API-et autentiseres: et token i headeren "Authorization: Bearer <token>".
            // Dette er det som lager Authorize-knappen.
            document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            };

            // Sier at schemet over GJELDER for API-et, slik at Swagger sender tokenet med i forespørslene.
            // Den tomme listen er scopes, som bare brukes av OAuth.
            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, document)] = []
            });

            // Ingenting asynkront skjer her, men interfacet krever at metoden returnerer en Task
            return Task.CompletedTask;
        }
    }
}