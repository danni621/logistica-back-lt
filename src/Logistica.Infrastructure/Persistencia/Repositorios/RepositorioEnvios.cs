using Logistica.Application.Contratos;
using Logistica.Application.Puertos.Salida;
using Logistica.Domain.Comun;
using Logistica.Domain.Envios;
using Logistica.Domain.Tarifas;
using Logistica.Infrastructure.Persistencia.Modelos;
using Logistica.Infrastructure.Persistencia.Semilla;
using Microsoft.EntityFrameworkCore;

namespace Logistica.Infrastructure.Persistencia.Repositorios;

/// <summary>Adaptador de salida EF Core para el agregado Envío.</summary>
public sealed class RepositorioEnvios(LogisticaDbContext db) : IRepositorioEnvios
{
    public async Task<Envio> RegistrarAsync(Envio envio, CancellationToken ct)
    {
        // La estrategia de reintentos de SQL Server exige envolver la transacción manual en ExecuteAsync.
        // El bloque es re-ejecutable: limpia el ChangeTracker y solo toca el dominio tras el commit.
        var estrategia = db.Database.CreateExecutionStrategy();
        var numero = await estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // UPDATE atómico con bloqueo de fila: dos ventas concurrentes nunca obtienen el mismo número
            // y, al ir en la misma transacción que el INSERT, un rollback no deja huecos en la numeración.
            var siguiente = await db.Database
                .SqlQuery<long>($"""
                    UPDATE dbo.Consecutivos WITH (ROWLOCK, UPDLOCK)
                    SET Valor = Valor + 1
                    OUTPUT inserted.Valor AS [Value]
                    WHERE Codigo = {DatosSemilla.ConsecutivoRemesa}
                    """)
                .ToListAsync(ct);

            if (siguiente.Count != 1)
                throw new ConfiguracionInvalidaException(
                    $"No existe el consecutivo '{DatosSemilla.ConsecutivoRemesa}' en la tabla Consecutivos.");

            db.Envios.Add(ARegistro(envio, siguiente[0]));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return siguiente[0];
        });

        envio.AsignarNumeroRemesa(numero);
        return envio;
    }

    public async Task<Envio?> ObtenerPorNumeroRemesaAsync(long numeroRemesa, CancellationToken ct)
    {
        var r = await db.Envios.AsNoTracking().FirstOrDefaultAsync(e => e.NumeroRemesa == numeroRemesa, ct);
        return r is null ? null : ADominio(r);
    }

    public async Task<PaginaResultado<Envio>> ListarAsync(int pagina, int tamanoPagina, CancellationToken ct)
    {
        var total = await db.Envios.CountAsync(ct);
        var registros = await db.Envios.AsNoTracking()
            .OrderByDescending(e => e.NumeroRemesa)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(ct);
        return new PaginaResultado<Envio>(registros.Select(ADominio).ToList(), pagina, tamanoPagina, total);
    }

    // ---------- Traducción dominio <-> persistencia ----------

    private static EnvioRegistro ARegistro(Envio e, long numero) => new()
    {
        Id = e.Id,
        NumeroRemesa = numero,
        Remitente = ARegistro(e.Remitente),
        Destinatario = ARegistro(e.Destinatario),
        PesoKg = e.PesoKg,
        LargoM = e.Dimensiones.LargoM,
        AnchoM = e.Dimensiones.AnchoM,
        AltoM = e.Dimensiones.AltoM,
        ValorDeclarado = e.ValorDeclarado,
        VolumenM3 = e.Liquidacion.VolumenM3,
        KgAdicionales = e.Liquidacion.KgAdicionales,
        ValorBruto = e.Liquidacion.ValorBruto,
        PorcentajeValorDeclarado = e.Liquidacion.PorcentajeValorDeclarado,
        CargoValorDeclarado = e.Liquidacion.CargoValorDeclarado,
        Subtotal = e.Liquidacion.Subtotal,
        PorcentajeIva = e.Liquidacion.PorcentajeIva,
        Iva = e.Liquidacion.Iva,
        Total = e.Liquidacion.Total,
        FechaRegistro = e.FechaRegistro,
        UsuarioRegistro = e.UsuarioRegistro
    };

    private static TerceroRegistro ARegistro(Tercero t) => new()
    {
        TipoDocumento = t.Documento.Tipo.ToString(),
        NumeroDocumento = t.Documento.Numero,
        PrimerNombre = t.Nombre.PrimerNombre,
        SegundoNombre = t.Nombre.SegundoNombre,
        PrimerApellido = t.Nombre.PrimerApellido,
        SegundoApellido = t.Nombre.SegundoApellido,
        CodigoCiudad = t.CodigoCiudad,
        NombreCiudad = t.NombreCiudad,
        Direccion = t.Direccion,
        Telefono = t.Telefono
    };

    private static Envio ADominio(EnvioRegistro r) => Envio.Reconstituir(
        r.Id, r.NumeroRemesa, ADominio(r.Remitente), ADominio(r.Destinatario), r.PesoKg,
        new Dimensiones(r.LargoM, r.AnchoM, r.AltoM), r.ValorDeclarado,
        new Liquidacion(r.VolumenM3, r.KgAdicionales, r.ValorBruto, r.PorcentajeValorDeclarado,
            r.CargoValorDeclarado, r.Subtotal, r.PorcentajeIva, r.Iva, r.Total),
        r.FechaRegistro, r.UsuarioRegistro);

    private static Tercero ADominio(TerceroRegistro t) => new(
        new DocumentoIdentidad(Enum.Parse<TipoDocumento>(t.TipoDocumento), t.NumeroDocumento),
        new NombrePersona(t.PrimerNombre, t.SegundoNombre, t.PrimerApellido, t.SegundoApellido),
        t.CodigoCiudad.Trim(), t.NombreCiudad, t.Direccion, t.Telefono);
}
