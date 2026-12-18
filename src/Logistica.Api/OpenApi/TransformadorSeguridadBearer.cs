using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Logistica.Api.OpenApi;

/// <summary>
/// Declara el esquema de seguridad Bearer (JWT) en el documento OpenAPI para que Swagger UI
/// muestre el botón "Authorize" y adjunte el header Authorization en cada prueba.
/// </summary>
internal sealed class TransformadorSeguridadBearer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
    {
        document.Info.Title = "Logística API — Admisión, Liquidación y Facturación";
        document.Info.Description =
            "1) Ejecute POST /api/auth/login con el usuario de prueba. 2) Copie el token. " +
            "3) Pulse 'Authorize' y péguelo. Los errores siguen el estándar ProblemDetails (RFC 7807) " +
            "con las extensiones 'codigo', 'traceId' y, en errores 400, 'errors' por campo.";

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Pegue solo el token (sin el prefijo 'Bearer')."
        };

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
        return Task.CompletedTask;
    }
}
