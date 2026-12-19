using Logistica.Domain.Comun;
using Logistica.Domain.Facturacion;
using Logistica.Domain.Tarifas;

namespace Logistica.Domain.Envios;

/// <summary>
/// Raíz de agregado de la venta de un envío. Se crea únicamente a través de <see cref="Registrar"/>,
/// que exige una liquidación calculada por el dominio (cero confianza en valores del cliente).
/// La factura se emite siempre a nombre del remitente (<see cref="TitularFactura"/>).
/// </summary>
public sealed class Envio
{
    public Guid Id { get; }
    public long? NumeroRemesa { get; private set; }
    public Tercero Remitente { get; }
    public Tercero Destinatario { get; }
    public decimal PesoKg { get; }
    public Dimensiones Dimensiones { get; }
    public decimal ValorDeclarado { get; }
    public Liquidacion Liquidacion { get; }
    public DateTimeOffset FechaRegistro { get; }
    public string UsuarioRegistro { get; }
    /// <summary>Numeración DIAN de la factura (se asigna en la misma transacción que la remesa).</summary>
    public DatosFactura? Factura { get; private set; }

    public Tercero TitularFactura => Remitente;

    private Envio(Guid id, long? numeroRemesa, Tercero remitente, Tercero destinatario, decimal pesoKg,
        Dimensiones dimensiones, decimal valorDeclarado, Liquidacion liquidacion,
        DateTimeOffset fechaRegistro, string usuarioRegistro, DatosFactura? factura = null)
    {
        Id = id;
        NumeroRemesa = numeroRemesa;
        Remitente = remitente;
        Destinatario = destinatario;
        PesoKg = pesoKg;
        Dimensiones = dimensiones;
        ValorDeclarado = valorDeclarado;
        Liquidacion = liquidacion;
        FechaRegistro = fechaRegistro;
        UsuarioRegistro = usuarioRegistro;
        Factura = factura;
    }

    /// <summary>Crea la venta liquidándola con los parámetros vigentes. Lanza excepción si viola una regla.</summary>
    public static Envio Registrar(Tercero remitente, Tercero destinatario, decimal pesoKg, Dimensiones dimensiones,
        decimal valorDeclarado, ParametrosTarifa parametros, LiquidadorEnvio liquidador,
        DateTimeOffset fechaRegistro, string usuarioRegistro)
    {
        ArgumentNullException.ThrowIfNull(remitente);
        ArgumentNullException.ThrowIfNull(destinatario);
        ArgumentNullException.ThrowIfNull(liquidador);
        if (string.IsNullOrWhiteSpace(usuarioRegistro))
            throw new DatoInvalidoException("usuario", "El usuario que registra es obligatorio.");

        var liquidacion = liquidador.Liquidar(pesoKg, dimensiones, valorDeclarado, parametros);

        return new Envio(Guid.NewGuid(), null, remitente, destinatario, pesoKg, dimensiones, valorDeclarado,
            liquidacion, fechaRegistro, usuarioRegistro);
    }

    /// <summary>Reconstituye un envío ya persistido (lo usa el adaptador de persistencia).</summary>
    public static Envio Reconstituir(Guid id, long numeroRemesa, Tercero remitente, Tercero destinatario,
        decimal pesoKg, Dimensiones dimensiones, decimal valorDeclarado, Liquidacion liquidacion,
        DateTimeOffset fechaRegistro, string usuarioRegistro, DatosFactura factura) =>
        new(id, numeroRemesa, remitente, destinatario, pesoKg, dimensiones, valorDeclarado, liquidacion,
            fechaRegistro, usuarioRegistro, factura);

    /// <summary>
    /// Asigna la numeración que entregan los consecutivos de BD (remesa y resolución DIAN).
    /// Solo puede hacerse una vez.
    /// </summary>
    public void AsignarNumeracion(long numeroRemesa, DatosFactura factura)
    {
        ArgumentNullException.ThrowIfNull(factura);
        if (NumeroRemesa is not null)
            throw new ReglaNegocioException("REMESA_YA_ASIGNADA", "El envío ya tiene número de remesa.");
        if (numeroRemesa <= 0)
            throw new ReglaNegocioException("REMESA_INVALIDA", "El número de remesa debe ser positivo.");
        if (factura.Numero < factura.RangoDesde || factura.Numero > factura.RangoHasta)
            throw new ReglaNegocioException("FACTURA_FUERA_DE_RANGO", "El número de factura está fuera del rango autorizado.");
        NumeroRemesa = numeroRemesa;
        Factura = factura;
    }
}
