using Logistica.Application.Contratos;
using Logistica.Application.Puertos.Salida;
using Logistica.Domain.Comun;
using Logistica.Domain.Envios;
using Logistica.Domain.Facturacion;
using Logistica.Domain.Tarifas;
using Logistica.Infrastructure.Persistencia.Modelos;
using Logistica.Infrastructure.Persistencia.Semilla;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Logistica.Infrastructure.Persistencia.Repositorios;

/// <summary>Adaptador de salida EF Core para el agregado Envío.</summary>
public sealed class RepositorioEnvios(LogisticaDbContext db, ILogger<RepositorioEnvios> logger) : IRepositorioEnvios
{
    public async Task<Envio> RegistrarAsync(Envio envio, CancellationToken ct)
    {
        // La estrategia de reintentos de SQL Server exige envolver la transacción manual en ExecuteAsync.
        // El bloque es re-ejecutable: limpia el ChangeTracker y solo toca el dominio tras el commit.
        var estrategia = db.Database.CreateExecutionStrategy();
        var (numero, factura) = await estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // 1) Remesa: UPDATE atómico con bloqueo de fila. Dos ventas concurrentes nunca obtienen el mismo
            //    número y, al ir en la misma transacción que el INSERT, un rollback no deja huecos.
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

            // 2) Factura: se bloquean las resoluciones activas (UPDLOCK + HOLDLOCK) y la REGLA de cuál usar
            //    (principal → contingencia) la decide el dominio, no el SQL.
            var registros = await db.Resoluciones
                .FromSql($"SELECT * FROM dbo.ResolucionesFacturacion WITH (UPDLOCK, HOLDLOCK) WHERE Activa = 1")
                .ToListAsync(ct);
            var resoluciones = registros.Select(ADominio).ToList();
            var datos = SelectorResolucion.Emitir(resoluciones, SelectorResolucion.FechaColombia(envio.FechaRegistro));

            var usada = resoluciones.Single(r => r.NumeroResolucion == datos.NumeroResolucion);
            registros.Single(r => r.Id == usada.Id).UltimoNumeroUsado = usada.UltimoNumeroUsado;

            db.Envios.Add(ARegistro(envio, siguiente[0], datos));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            if (datos.EsContingencia || usada.RequiereAlerta)
                logger.LogWarning(
                    "Facturación DIAN: resolución {Resolucion} ({Tipo}) al {Consumo}% con {Disponibles} números disponibles.",
                    usada.NumeroResolucion, usada.EsContingencia ? "CONTINGENCIA" : "principal",
                    usada.PorcentajeConsumo, usada.Disponibles);

            return (siguiente[0], datos);
        });

        envio.AsignarNumeracion(numero, factura);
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

    private static EnvioRegistro ARegistro(Envio e, long numero, DatosFactura f) => new()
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
        UsuarioRegistro = e.UsuarioRegistro,
        FacturaPrefijo = f.Prefijo,
        FacturaNumero = f.Numero,
        FacturaResolucion = f.NumeroResolucion,
        FacturaRangoDesde = f.RangoDesde,
        FacturaRangoHasta = f.RangoHasta,
        FacturaVigenciaDesde = f.VigenciaDesde,
        FacturaVigenciaHasta = f.VigenciaHasta,
        FacturaContingencia = f.EsContingencia,
        FacturaEstado = f.Estado.ToString()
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
        r.FechaRegistro, r.UsuarioRegistro,
        new DatosFactura(r.FacturaPrefijo, r.FacturaNumero, r.FacturaResolucion, r.FacturaRangoDesde,
            r.FacturaRangoHasta, r.FacturaVigenciaDesde, r.FacturaVigenciaHasta, r.FacturaContingencia,
            Enum.Parse<EstadoFactura>(r.FacturaEstado)));

    internal static ResolucionFacturacion ADominio(ResolucionFacturacionRegistro r) => new(
        r.Id, r.NumeroResolucion, r.Prefijo, r.RangoDesde, r.RangoHasta, r.UltimoNumeroUsado,
        r.VigenciaDesde, r.VigenciaHasta, r.Activa, r.EsContingencia);

    private static Tercero ADominio(TerceroRegistro t) => new(
        new DocumentoIdentidad(Enum.Parse<TipoDocumento>(t.TipoDocumento), t.NumeroDocumento),
        new NombrePersona(t.PrimerNombre, t.SegundoNombre, t.PrimerApellido, t.SegundoApellido),
        t.CodigoCiudad.Trim(), t.NombreCiudad, t.Direccion, t.Telefono);
}
