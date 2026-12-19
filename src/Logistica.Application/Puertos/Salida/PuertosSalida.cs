using Logistica.Application.Contratos;
using Logistica.Domain.Catalogos;
using Logistica.Domain.Envios;
using Logistica.Domain.Facturacion;
using Logistica.Domain.Tarifas;
using Logistica.Domain.Usuarios;

namespace Logistica.Application.Puertos.Salida;

// Puertos de salida (driven ports): lo que el núcleo NECESITA del mundo exterior.
// Infraestructura los implementa como adaptadores (EF Core, PBKDF2, JWT...).

public interface IRepositorioEnvios
{
    /// <summary>
    /// Persiste el envío asignándole, en UNA misma transacción, el siguiente número de remesa
    /// y el siguiente número de factura de la resolución DIAN vigente (principal o contingencia).
    /// </summary>
    Task<Envio> RegistrarAsync(Envio envio, CancellationToken ct);

    Task<Envio?> ObtenerPorNumeroRemesaAsync(long numeroRemesa, CancellationToken ct);

    Task<PaginaResultado<Envio>> ListarAsync(int pagina, int tamanoPagina, CancellationToken ct);
}

public interface IRepositorioParametros
{
    /// <summary>Lee la parametrización vigente directamente de BD (sin caché: los cambios aplican de inmediato).</summary>
    Task<ParametrosTarifa> ObtenerVigentesAsync(CancellationToken ct);
}

public interface IRepositorioResoluciones
{
    Task<IReadOnlyList<ResolucionFacturacion>> ListarAsync(CancellationToken ct);
}

public interface IRepositorioCiudades
{
    Task<IReadOnlyList<Ciudad>> ListarAsync(CancellationToken ct);
}

public interface IRepositorioUsuarios
{
    Task<Usuario?> ObtenerPorNombreUsuarioAsync(string nombreUsuario, CancellationToken ct);
}

public interface IHasherContrasena
{
    string Hashear(string contrasena);
    bool Verificar(string contrasena, string hash);
}

public sealed record TokenEmitido(string Token, DateTimeOffset ExpiraEn);

public interface IGeneradorToken
{
    TokenEmitido Generar(Usuario usuario);
}
