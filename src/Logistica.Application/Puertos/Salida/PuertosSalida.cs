using Logistica.Application.Contratos;
using Logistica.Domain.Catalogos;
using Logistica.Domain.Envios;
using Logistica.Domain.Tarifas;
using Logistica.Domain.Usuarios;

namespace Logistica.Application.Puertos.Salida;

// Puertos de salida (driven ports): lo que el núcleo NECESITA del mundo exterior.
// Infraestructura los implementa como adaptadores (EF Core, PBKDF2, JWT...).

public interface IRepositorioEnvios
{
    /// <summary>
    /// Persiste el envío asignándole el siguiente número de remesa del consecutivo en BD,
    /// dentro de una misma transacción (sin huecos ni duplicados).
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
