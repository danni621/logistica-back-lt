using Logistica.Application.Puertos.Salida;
using Logistica.Domain.Catalogos;
using Logistica.Domain.Comun;
using Logistica.Domain.Facturacion;
using Logistica.Domain.Tarifas;
using Logistica.Domain.Usuarios;
using Logistica.Infrastructure.Persistencia.Semilla;
using Microsoft.EntityFrameworkCore;

namespace Logistica.Infrastructure.Persistencia.Repositorios;

/// <summary>
/// Lee los parámetros en cada petición (AsNoTracking, sin caché) para que un cambio hecho
/// directamente en la BD se refleje en la siguiente liquidación sin reiniciar ni recompilar.
/// </summary>
public sealed class RepositorioParametros(LogisticaDbContext db) : IRepositorioParametros
{
    public async Task<ParametrosTarifa> ObtenerVigentesAsync(CancellationToken ct)
    {
        var valores = await db.Parametros.AsNoTracking().ToDictionaryAsync(p => p.Codigo, p => p.Valor, ct);
        var rangos = await db.RangosValorDeclarado.AsNoTracking()
            .Select(r => new RangoValorDeclarado(r.Desde, r.Hasta, r.Porcentaje))
            .ToListAsync(ct);

        decimal Leer(string codigo) => valores.TryGetValue(codigo, out var v)
            ? v
            : throw new ConfiguracionInvalidaException($"Falta el parámetro '{codigo}' en la tabla ParametrosNegocio.");

        return new ParametrosTarifa(
            tarifaBase: Leer(CodigosParametro.TarifaBase),
            pesoBaseKg: Leer(CodigosParametro.PesoBaseKg),
            valorKgAdicional: Leer(CodigosParametro.ValorKgAdicional),
            topeValorDeclarado: Leer(CodigosParametro.TopeValorDeclarado),
            limiteVolumenM3: Leer(CodigosParametro.LimiteVolumenM3),
            porcentajeIva: Leer(CodigosParametro.PorcentajeIva),
            rangos: rangos);
    }
}

public sealed class RepositorioCiudades(LogisticaDbContext db) : IRepositorioCiudades
{
    public async Task<IReadOnlyList<Ciudad>> ListarAsync(CancellationToken ct) =>
        await db.Ciudades.AsNoTracking()
            .OrderBy(c => c.Nombre)
            .Select(c => new Ciudad(c.Codigo.Trim(), c.Nombre, c.Departamento))
            .ToListAsync(ct);
}

public sealed class RepositorioUsuarios(LogisticaDbContext db) : IRepositorioUsuarios
{
    public async Task<Usuario?> ObtenerPorNombreUsuarioAsync(string nombreUsuario, CancellationToken ct)
    {
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.NombreUsuario == nombreUsuario, ct);
        return u is null ? null : new Usuario(u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol, u.HashContrasena, u.Activo);
    }
}

public sealed class RepositorioResoluciones(LogisticaDbContext db) : IRepositorioResoluciones
{
    public async Task<IReadOnlyList<ResolucionFacturacion>> ListarAsync(CancellationToken ct) =>
        (await db.Resoluciones.AsNoTracking().ToListAsync(ct)).Select(RepositorioEnvios.ADominio).ToList();
}
