using Logistica.Application.Contratos;
using Logistica.Application.Envios;
using Logistica.Application.Puertos.Entrada;
using Logistica.Application.Puertos.Salida;
using Logistica.Domain.Comun;
using Logistica.Domain.Envios;
using Logistica.Domain.Tarifas;

namespace Logistica.Application.CasosDeUso;

public sealed class AutenticarUsuario(IRepositorioUsuarios usuarios, IHasherContrasena hasher, IGeneradorToken tokens)
    : IAutenticarUsuario
{
    public async Task<SesionDto> EjecutarAsync(LoginComando comando, CancellationToken ct)
    {
        if (comando is null || string.IsNullOrWhiteSpace(comando.Usuario) || string.IsNullOrWhiteSpace(comando.Contrasena))
            throw new DatoInvalidoException(new Dictionary<string, string[]>
            {
                ["usuario"] = ["Usuario y contraseña son obligatorios."]
            });

        var usuario = await usuarios.ObtenerPorNombreUsuarioAsync(comando.Usuario.Trim(), ct);

        // Mismo error para usuario inexistente o contraseña errada: no revela qué usuarios existen.
        if (usuario is null || !usuario.Activo || !hasher.Verificar(comando.Contrasena, usuario.HashContrasena))
            throw new CredencialesInvalidasException();

        var token = tokens.Generar(usuario);
        return new SesionDto(token.Token, token.ExpiraEn, usuario.NombreUsuario, usuario.NombreCompleto, usuario.Rol);
    }
}

public sealed class ObtenerConfiguracionTarifas(IRepositorioParametros parametros) : IObtenerConfiguracionTarifas
{
    public async Task<ConfiguracionTarifasDto> EjecutarAsync(CancellationToken ct)
    {
        var p = await parametros.ObtenerVigentesAsync(ct);
        return new ConfiguracionTarifasDto(p.TarifaBase, p.PesoBaseKg, p.ValorKgAdicional, p.TopeValorDeclarado,
            p.LimiteVolumenM3, p.PorcentajeIva,
            p.Rangos.Select(r => new RangoValorDeclaradoDto(r.Desde, r.Hasta, r.Porcentaje)).ToList());
    }
}

public sealed class ListarCiudades(IRepositorioCiudades ciudades) : IListarCiudades
{
    public async Task<IReadOnlyList<CiudadDto>> EjecutarAsync(CancellationToken ct) =>
        (await ciudades.ListarAsync(ct)).Select(c => new CiudadDto(c.Codigo, c.Nombre, c.Departamento)).ToList();
}

public sealed class CotizarEnvio(IRepositorioParametros parametros, LiquidadorEnvio liquidador) : ICotizarEnvio
{
    public async Task<LiquidacionDto> EjecutarAsync(PaqueteDto paquete, CancellationToken ct)
    {
        var dimensiones = new ValidadorEnvio().ValidarPaqueteSolo(paquete);
        var p = await parametros.ObtenerVigentesAsync(ct);
        return liquidador.Liquidar(paquete.PesoKg, dimensiones, paquete.ValorDeclarado, p).ADto();
    }
}

public sealed class RegistrarEnvio(
    IRepositorioEnvios envios,
    IRepositorioParametros parametros,
    IRepositorioCiudades ciudades,
    LiquidadorEnvio liquidador,
    TimeProvider reloj) : IRegistrarEnvio
{
    public async Task<EnvioDetalleDto> EjecutarAsync(RegistrarEnvioComando comando, string usuario, CancellationToken ct)
    {
        // 1) Revalidación estricta del contrato (cero confianza en el cliente)
        var catalogo = await ciudades.ListarAsync(ct);
        var (remitente, destinatario, dimensiones) = new ValidadorEnvio().Validar(comando, catalogo.ToList());

        // 2) Parámetros vigentes en BD y 3) liquidación + reglas de bloqueo en el dominio
        var p = await parametros.ObtenerVigentesAsync(ct);
        var envio = Envio.Registrar(remitente, destinatario, comando.Paquete.PesoKg, dimensiones,
            comando.Paquete.ValorDeclarado, p, liquidador, reloj.GetUtcNow(), usuario);

        // 4) Persistencia con número de remesa consecutivo
        var registrado = await envios.RegistrarAsync(envio, ct);
        return registrado.ADetalle();
    }
}

public sealed class ConsultarEnvio(IRepositorioEnvios envios) : IConsultarEnvio
{
    public async Task<EnvioDetalleDto> EjecutarAsync(long numeroRemesa, CancellationToken ct)
    {
        var envio = await envios.ObtenerPorNumeroRemesaAsync(numeroRemesa, ct)
                    ?? throw new RecursoNoEncontradoException("La remesa", numeroRemesa);
        return envio.ADetalle();
    }
}

public sealed class ReporteVentas(IRepositorioEnvios envios) : IReporteVentas
{
    public const int TamanoMaximo = 100;

    public async Task<PaginaResultado<EnvioResumenDto>> EjecutarAsync(int pagina, int tamanoPagina, CancellationToken ct)
    {
        pagina = Math.Max(1, pagina);
        tamanoPagina = Math.Clamp(tamanoPagina, 1, TamanoMaximo);
        var resultado = await envios.ListarAsync(pagina, tamanoPagina, ct);
        return new PaginaResultado<EnvioResumenDto>(
            resultado.Items.Select(e => e.AResumen()).ToList(),
            resultado.Pagina, resultado.TamanoPagina, resultado.TotalRegistros);
    }
}
