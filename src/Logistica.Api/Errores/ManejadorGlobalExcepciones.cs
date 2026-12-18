using Logistica.Domain.Comun;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Logistica.Api.Errores;

/// <summary>
/// Punto único de traducción de excepciones a ProblemDetails (RFC 7807 / 9457).
/// El dominio lanza excepciones semánticas; aquí se decide el código HTTP.
/// </summary>
public sealed class ManejadorGlobalExcepciones(IProblemDetailsService problemDetails, ILogger<ManejadorGlobalExcepciones> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var (status, titulo, codigo, detalle) = ex switch
        {
            DatoInvalidoException e => (StatusCodes.Status400BadRequest, "Datos de entrada inválidos", e.Codigo, e.Message),
            CredencialesInvalidasException e => (StatusCodes.Status401Unauthorized, "No autorizado", e.Codigo, e.Message),
            RecursoNoEncontradoException e => (StatusCodes.Status404NotFound, "Recurso no encontrado", e.Codigo, e.Message),
            ReglaNegocioException e => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", e.Codigo, e.Message),
            ConfiguracionInvalidaException e => (StatusCodes.Status500InternalServerError, "Parametrización inválida", e.Codigo, e.Message),
            BadHttpRequestException e => (e.StatusCode, "Solicitud inválida", "SOLICITUD_INVALIDA", e.Message),
            OperationCanceledException => (499, "Solicitud cancelada", "CANCELADA", "El cliente canceló la solicitud."),
            // Nunca se exponen detalles internos (stack, SQL) de errores no controlados.
            _ => (StatusCodes.Status500InternalServerError, "Error interno", "ERROR_INESPERADO",
                "Ocurrió un error inesperado. Comuníquese con soporte indicando el traceId.")
        };

        if (status >= 500) logger.LogError(ex, "Error no controlado ({Codigo})", codigo);
        else logger.LogInformation("Excepción controlada {Codigo}: {Mensaje}", codigo, ex.Message);

        var problema = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalle,
            Type = $"https://httpstatuses.io/{status}"
        };
        problema.Extensions["codigo"] = codigo;
        if (ex is DatoInvalidoException invalido) problema.Extensions["errors"] = invalido.Errores;

        http.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = problema,
            Exception = ex
        });
    }
}
