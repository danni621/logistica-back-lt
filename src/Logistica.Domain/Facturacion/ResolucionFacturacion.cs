using Logistica.Domain.Comun;

namespace Logistica.Domain.Facturacion;

public enum EstadoFactura
{
    PendienteDian = 1, // emitida localmente, a la espera de transmisión (flujo asíncrono del Anexo 2)
    Aceptada = 2,      // validada por la DIAN (CUFE asignado)
    Rechazada = 3      // rechazo de negocio: requiere corrección y reproceso
}

public enum EstadoResolucion { EnUso, Disponible, Agotada, Vencida, NoVigenteAun, Inactiva }

/// <summary>
/// Resolución DIAN de autorización de numeración de facturación electrónica.
/// Es parametrizable en BD: se activa/desactiva con <see cref="Activa"/> y puede marcarse como
/// de contingencia. Cuando la principal se agota o vence, entra automáticamente la de contingencia.
/// </summary>
public sealed class ResolucionFacturacion
{
    public int Id { get; }
    public string NumeroResolucion { get; }
    public string Prefijo { get; }
    public long RangoDesde { get; }
    public long RangoHasta { get; }
    /// <summary>Último número emitido. Arranca en RangoDesde - 1 (ninguno usado).</summary>
    public long UltimoNumeroUsado { get; private set; }
    public DateOnly VigenciaDesde { get; }
    public DateOnly VigenciaHasta { get; }
    public bool Activa { get; }
    public bool EsContingencia { get; }

    /// <summary>Porcentaje de consumo a partir del cual se alerta para tramitar una nueva resolución.</summary>
    public const decimal UmbralAlertaPorcentaje = 90m;

    public ResolucionFacturacion(int id, string numeroResolucion, string prefijo, long rangoDesde, long rangoHasta,
        long ultimoNumeroUsado, DateOnly vigenciaDesde, DateOnly vigenciaHasta, bool activa, bool esContingencia)
    {
        prefijo = (prefijo ?? string.Empty).Trim().ToUpperInvariant();
        if (prefijo.Length is < 1 or > 4 || !prefijo.All(char.IsLetterOrDigit))
            throw new ConfiguracionInvalidaException($"Resolución {numeroResolucion}: el prefijo debe tener de 1 a 4 caracteres alfanuméricos.");
        if (string.IsNullOrWhiteSpace(numeroResolucion))
            throw new ConfiguracionInvalidaException("La resolución de facturación no tiene número.");
        if (rangoDesde <= 0 || rangoHasta < rangoDesde)
            throw new ConfiguracionInvalidaException($"Resolución {numeroResolucion}: rango de numeración inválido.");
        if (ultimoNumeroUsado < rangoDesde - 1 || ultimoNumeroUsado > rangoHasta)
            throw new ConfiguracionInvalidaException($"Resolución {numeroResolucion}: el último número usado está fuera del rango autorizado.");
        if (vigenciaHasta < vigenciaDesde)
            throw new ConfiguracionInvalidaException($"Resolución {numeroResolucion}: vigencia inválida.");

        Id = id;
        NumeroResolucion = numeroResolucion.Trim();
        Prefijo = prefijo;
        RangoDesde = rangoDesde;
        RangoHasta = rangoHasta;
        UltimoNumeroUsado = ultimoNumeroUsado;
        VigenciaDesde = vigenciaDesde;
        VigenciaHasta = vigenciaHasta;
        Activa = activa;
        EsContingencia = esContingencia;
    }

    public long TotalAutorizado => RangoHasta - RangoDesde + 1;
    public long Disponibles => RangoHasta - UltimoNumeroUsado;
    public decimal PorcentajeConsumo => Math.Round((UltimoNumeroUsado - RangoDesde + 1) * 100m / TotalAutorizado, 2);
    public bool RequiereAlerta => PorcentajeConsumo >= UmbralAlertaPorcentaje;

    public bool PuedeEmitir(DateOnly fecha) =>
        Activa && fecha >= VigenciaDesde && fecha <= VigenciaHasta && Disponibles > 0;

    /// <summary>Estado sin considerar las demás resoluciones (EnUso lo decide el selector).</summary>
    public EstadoResolucion EstadoPropio(DateOnly fecha) =>
        !Activa ? EstadoResolucion.Inactiva
        : Disponibles <= 0 ? EstadoResolucion.Agotada
        : fecha > VigenciaHasta ? EstadoResolucion.Vencida
        : fecha < VigenciaDesde ? EstadoResolucion.NoVigenteAun
        : EstadoResolucion.Disponible;

    internal long TomarSiguiente(DateOnly fecha)
    {
        if (!PuedeEmitir(fecha))
            throw new ReglaNegocioException("RESOLUCION_NO_DISPONIBLE", $"La resolución {NumeroResolucion} no puede emitir.");
        return ++UltimoNumeroUsado;
    }
}

/// <summary>Fotografía de la numeración con la que se emitió una factura (inmutable, va impresa en ella).</summary>
public sealed record DatosFactura(
    string Prefijo,
    long Numero,
    string NumeroResolucion,
    long RangoDesde,
    long RangoHasta,
    DateOnly VigenciaDesde,
    DateOnly VigenciaHasta,
    bool EsContingencia,
    EstadoFactura Estado)
{
    public string NumeroCompleto => $"{Prefijo}{Numero}";
}

public sealed class SinResolucionVigenteException() : ReglaNegocioException(
    "SIN_RESOLUCION_VIGENTE",
    "No hay una resolución de facturación DIAN activa, vigente y con numeración disponible (ni principal ni de contingencia). " +
    "La venta no puede facturarse: contacte al área contable.");

/// <summary>
/// Regla de selección (servicio de dominio puro): primero las principales y luego las de contingencia;
/// dentro de cada grupo, la de vigencia más antigua y después el rango más bajo (se consume en orden).
/// </summary>
public static class SelectorResolucion
{
    public static ResolucionFacturacion? Seleccionar(IEnumerable<ResolucionFacturacion> resoluciones, DateOnly fecha) =>
        resoluciones
            .Where(r => r.PuedeEmitir(fecha))
            .OrderBy(r => r.EsContingencia)
            .ThenBy(r => r.VigenciaDesde)
            .ThenBy(r => r.RangoDesde)
            .FirstOrDefault();

    /// <summary>Toma el siguiente número de la resolución que corresponde. Muta la resolución elegida.</summary>
    public static DatosFactura Emitir(IEnumerable<ResolucionFacturacion> resoluciones, DateOnly fecha)
    {
        var r = Seleccionar(resoluciones, fecha) ?? throw new SinResolucionVigenteException();
        var numero = r.TomarSiguiente(fecha);
        return new DatosFactura(r.Prefijo, numero, r.NumeroResolucion, r.RangoDesde, r.RangoHasta,
            r.VigenciaDesde, r.VigenciaHasta, r.EsContingencia, EstadoFactura.PendienteDian);
    }

    /// <summary>Fecha civil colombiana (UTC-5, sin horario de verano) para evaluar la vigencia.</summary>
    public static DateOnly FechaColombia(DateTimeOffset instante) =>
        DateOnly.FromDateTime(instante.ToOffset(TimeSpan.FromHours(-5)).DateTime);
}
