using Logistica.Application.Contratos;

namespace Logistica.Application.Puertos.Entrada;

// Puertos de entrada (driving ports): los casos de uso que ofrece el núcleo.
// El adaptador de entrada (controladores REST) solo depende de estas interfaces.

public interface IAutenticarUsuario
{
    Task<SesionDto> EjecutarAsync(LoginComando comando, CancellationToken ct);
}

public interface IObtenerConfiguracionTarifas
{
    Task<ConfiguracionTarifasDto> EjecutarAsync(CancellationToken ct);
}

public interface IListarCiudades
{
    Task<IReadOnlyList<CiudadDto>> EjecutarAsync(CancellationToken ct);
}

public interface ICotizarEnvio
{
    Task<LiquidacionDto> EjecutarAsync(PaqueteDto paquete, CancellationToken ct);
}

public interface IRegistrarEnvio
{
    Task<EnvioDetalleDto> EjecutarAsync(RegistrarEnvioComando comando, string usuario, CancellationToken ct);
}

public interface IConsultarEnvio
{
    Task<EnvioDetalleDto> EjecutarAsync(long numeroRemesa, CancellationToken ct);
}

public interface IReporteVentas
{
    Task<PaginaResultado<EnvioResumenDto>> EjecutarAsync(int pagina, int tamanoPagina, CancellationToken ct);
}

public interface IConsultarResoluciones
{
    Task<IReadOnlyList<ResolucionEstadoDto>> EjecutarAsync(CancellationToken ct);
}
