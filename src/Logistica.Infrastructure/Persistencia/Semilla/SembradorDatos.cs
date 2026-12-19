using Logistica.Application.Puertos.Salida;
using Logistica.Infrastructure.Persistencia.Modelos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Logistica.Infrastructure.Persistencia.Semilla;

/// <summary>
/// Carga inicial IDEMPOTENTE de solo-inserción: para cada registro verifica únicamente si su clave
/// existe. Si ya existe NO lo toca, aunque su valor haya sido modificado en BD (ej. el evaluador
/// cambia un porcentaje y reinicia la API: el cambio se conserva).
/// </summary>
public sealed class SembradorDatos(LogisticaDbContext db, IHasherContrasena hasher, ILogger<SembradorDatos> logger)
{
    public async Task SembrarAsync(CancellationToken ct = default)
    {
        var insertados = 0;

        var parametros = await db.Parametros.Select(p => p.Codigo).ToHashSetAsync(ct);
        foreach (var (codigo, valor, descripcion) in DatosSemilla.Parametros.Where(p => !parametros.Contains(p.Codigo)))
        {
            db.Parametros.Add(new ParametroRegistro { Codigo = codigo, Valor = valor, Descripcion = descripcion });
            insertados++;
        }

        var rangos = await db.RangosValorDeclarado.Select(r => r.Codigo).ToHashSetAsync(ct);
        foreach (var r in DatosSemilla.Rangos.Where(r => !rangos.Contains(r.Codigo)))
        {
            db.RangosValorDeclarado.Add(new RangoValorDeclaradoRegistro
            {
                Codigo = r.Codigo, Desde = r.Desde, Hasta = r.Hasta, Porcentaje = r.Porcentaje, Descripcion = r.Descripcion
            });
            insertados++;
        }

        var ciudades = await db.Ciudades.Select(c => c.Codigo).ToHashSetAsync(ct);
        foreach (var c in DatosSemilla.Ciudades.Where(c => !ciudades.Contains(c.Codigo)))
        {
            db.Ciudades.Add(new CiudadRegistro { Codigo = c.Codigo, Nombre = c.Nombre, Departamento = c.Departamento });
            insertados++;
        }

        var usuarios = await db.Usuarios.Select(u => u.NombreUsuario).ToHashSetAsync(ct);
        foreach (var u in DatosSemilla.Usuarios.Where(u => !usuarios.Contains(u.Usuario)))
        {
            db.Usuarios.Add(new UsuarioRegistro
            {
                Id = Guid.NewGuid(),
                NombreUsuario = u.Usuario,
                NombreCompleto = u.NombreCompleto,
                Rol = u.Rol,
                HashContrasena = hasher.Hashear(u.Contrasena),
                Activo = true
            });
            insertados++;
        }

        var resoluciones = await db.Resoluciones.Select(r => r.NumeroResolucion).ToHashSetAsync(ct);
        foreach (var r in DatosSemilla.Resoluciones.Where(r => !resoluciones.Contains(r.Resolucion)))
        {
            db.Resoluciones.Add(new ResolucionFacturacionRegistro
            {
                NumeroResolucion = r.Resolucion, Prefijo = r.Prefijo, RangoDesde = r.Desde, RangoHasta = r.Hasta,
                UltimoNumeroUsado = r.Desde - 1, VigenciaDesde = r.VigenciaDesde, VigenciaHasta = r.VigenciaHasta,
                Activa = true, EsContingencia = r.Contingencia, Descripcion = r.Descripcion
            });
            insertados++;
        }

        if (!await db.Consecutivos.AnyAsync(c => c.Codigo == DatosSemilla.ConsecutivoRemesa, ct))
        {
            db.Consecutivos.Add(new ConsecutivoRegistro
            {
                Codigo = DatosSemilla.ConsecutivoRemesa,
                Valor = DatosSemilla.ValorInicialConsecutivo
            });
            insertados++;
        }

        if (insertados > 0) await db.SaveChangesAsync(ct);
        logger.LogInformation("Data seeding idempotente: {Insertados} registros nuevos insertados (los existentes no se modificaron).",
            insertados);
    }
}
