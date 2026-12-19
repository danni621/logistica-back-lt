using Logistica.Application.Contratos;
using Logistica.Application.Puertos.Entrada;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Logistica.Api.Controladores;

// Adaptadores de entrada REST. No contienen reglas: delegan en los puertos de entrada (casos de uso).

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(IAutenticarUsuario autenticar) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(Politicas.LimiteLogin)]
    [EndpointSummary("Autentica al usuario y emite un JWT firmado (HS256).")]
    [ProducesResponseType<SesionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SesionDto>> Login([FromBody] LoginComando comando, CancellationToken ct) =>
        Ok(await autenticar.EjecutarAsync(comando, ct));
}

[ApiController]
[Authorize]
[Route("api/catalogos")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class CatalogosController(IListarCiudades listarCiudades) : ControllerBase
{
    [HttpGet("ciudades")]
    [EndpointSummary("Catálogo de ciudades (capitales de Colombia) cargado desde BD.")]
    [ProducesResponseType<IReadOnlyList<CiudadDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CiudadDto>>> Ciudades(CancellationToken ct) =>
        Ok(await listarCiudades.EjecutarAsync(ct));
}

[ApiController]
[Authorize]
[Route("api/configuracion")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ConfiguracionController(IObtenerConfiguracionTarifas obtener) : ControllerBase
{
    [HttpGet("tarifas")]
    [EndpointSummary("Parámetros tarifarios vigentes en BD (alimentan el pre-cálculo del frontend).")]
    [ProducesResponseType<ConfiguracionTarifasDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ConfiguracionTarifasDto>> Tarifas(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store"; // siempre el valor vigente
        return Ok(await obtener.EjecutarAsync(ct));
    }
}

[ApiController]
[Authorize]
[Route("api/envios")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class EnviosController(IRegistrarEnvio registrar, ICotizarEnvio cotizar, IConsultarEnvio consultar)
    : ControllerBase
{
    [HttpPost("cotizar")]
    [EndpointSummary("Liquida un paquete sin registrar la venta (validación de servidor del pre-cálculo).")]
    [ProducesResponseType<LiquidacionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<LiquidacionDto>> Cotizar([FromBody] PaqueteDto paquete, CancellationToken ct) =>
        Ok(await cotizar.EjecutarAsync(paquete, ct));

    [HttpPost]
    [EndpointSummary("Registra la venta: revalida, liquida en el dominio y asigna el número de remesa.")]
    [EndpointDescription(
        "422 VALOR_DECLARADO_EXCEDIDO si el valor declarado supera el tope; " +
        "422 VOLUMEN_EXCEDIDO si L×A×H supera el límite; 422 SIN_RESOLUCION_VIGENTE si no hay numeración DIAN " +
        "disponible (ni principal ni contingencia); 400 DATOS_INVALIDOS con el detalle por campo.")]
    [ProducesResponseType<EnvioDetalleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<EnvioDetalleDto>> Registrar([FromBody] RegistrarEnvioComando comando, CancellationToken ct)
    {
        var usuario = User.Identity?.Name ?? "desconocido";
        var envio = await registrar.EjecutarAsync(comando, usuario, ct);
        return CreatedAtAction(nameof(ObtenerPorRemesa), new { numeroRemesa = envio.NumeroRemesa }, envio);
    }

    [HttpGet("{numeroRemesa:long}")]
    [EndpointSummary("Detalle de una venta: datos de la remesa (guía) y de la factura (a nombre del remitente).")]
    [ProducesResponseType<EnvioDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EnvioDetalleDto>> ObtenerPorRemesa(long numeroRemesa, CancellationToken ct) =>
        Ok(await consultar.EjecutarAsync(numeroRemesa, ct));
}

[ApiController]
[Authorize(Policy = Politicas.Reportes)]
[Route("api/reportes")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class ReportesController(IReporteVentas reporte) : ControllerBase
{
    [HttpGet("ventas")]
    [EndpointSummary("Reporte paginado de ventas (solo rol Coordinador; Operador recibe 403).")]
    [ProducesResponseType<PaginaResultado<EnvioResumenDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginaResultado<EnvioResumenDto>>> Ventas(
        [FromQuery] int pagina = 1, [FromQuery] int tamanoPagina = 20, CancellationToken ct = default) =>
        Ok(await reporte.EjecutarAsync(pagina, tamanoPagina, ct));
}

[ApiController]
[Authorize(Policy = Politicas.Reportes)]
[Route("api/facturacion")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class FacturacionController(IConsultarResoluciones consultar) : ControllerBase
{
    [HttpGet("resoluciones")]
    [EndpointSummary("Estado de las resoluciones DIAN: cuál emite ahora, consumo, vigencia y alertas.")]
    [ProducesResponseType<IReadOnlyList<ResolucionEstadoDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ResolucionEstadoDto>>> Resoluciones(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await consultar.EjecutarAsync(ct));
    }
}

public static class Politicas
{
    public const string Reportes = "Reportes";
    public const string LimiteLogin = "login";
}
