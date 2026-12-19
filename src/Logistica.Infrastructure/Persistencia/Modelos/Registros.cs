namespace Logistica.Infrastructure.Persistencia.Modelos;

// Modelos de persistencia (tablas). Están separados de las entidades de dominio a propósito:
// el dominio no conoce EF Core ni tiene setters públicos o constructores vacíos para el ORM.
// Los repositorios (adaptadores de salida) traducen entre ambos mundos.

public sealed class EnvioRegistro
{
    public Guid Id { get; set; }
    public long NumeroRemesa { get; set; }
    public TerceroRegistro Remitente { get; set; } = new();
    public TerceroRegistro Destinatario { get; set; } = new();

    public decimal PesoKg { get; set; }
    public decimal LargoM { get; set; }
    public decimal AnchoM { get; set; }
    public decimal AltoM { get; set; }
    public decimal ValorDeclarado { get; set; }

    // Fotografía de la liquidación al momento de la venta: si mañana cambian
    // las tarifas en BD, la factura histórica no cambia.
    public decimal VolumenM3 { get; set; }
    public decimal KgAdicionales { get; set; }
    public decimal ValorBruto { get; set; }
    public decimal PorcentajeValorDeclarado { get; set; }
    public decimal CargoValorDeclarado { get; set; }
    public decimal Subtotal { get; set; }
    public decimal PorcentajeIva { get; set; }
    public decimal Iva { get; set; }
    public decimal Total { get; set; }

    public DateTimeOffset FechaRegistro { get; set; }
    public string UsuarioRegistro { get; set; } = string.Empty;

    // Numeración DIAN con la que se emitió la factura (fotografía de la resolución usada).
    public string FacturaPrefijo { get; set; } = string.Empty;
    public long FacturaNumero { get; set; }
    public string FacturaResolucion { get; set; } = string.Empty;
    public long FacturaRangoDesde { get; set; }
    public long FacturaRangoHasta { get; set; }
    public DateOnly FacturaVigenciaDesde { get; set; }
    public DateOnly FacturaVigenciaHasta { get; set; }
    public bool FacturaContingencia { get; set; }
    public string FacturaEstado { get; set; } = string.Empty;
}

/// <summary>Resolución DIAN de numeración. Se activa/desactiva y se agrega directamente en BD.</summary>
public sealed class ResolucionFacturacionRegistro
{
    public int Id { get; set; }
    public string NumeroResolucion { get; set; } = string.Empty;
    public string Prefijo { get; set; } = string.Empty;
    public long RangoDesde { get; set; }
    public long RangoHasta { get; set; }
    public long UltimoNumeroUsado { get; set; }
    public DateOnly VigenciaDesde { get; set; }
    public DateOnly VigenciaHasta { get; set; }
    public bool Activa { get; set; }
    public bool EsContingencia { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

public sealed class TerceroRegistro
{
    public string TipoDocumento { get; set; } = string.Empty;
    public string NumeroDocumento { get; set; } = string.Empty;
    public string PrimerNombre { get; set; } = string.Empty;
    public string? SegundoNombre { get; set; }
    public string PrimerApellido { get; set; } = string.Empty;
    public string? SegundoApellido { get; set; }
    public string CodigoCiudad { get; set; } = string.Empty;
    public string NombreCiudad { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
}

public sealed class ParametroRegistro
{
    public string Codigo { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

public sealed class RangoValorDeclaradoRegistro
{
    public string Codigo { get; set; } = string.Empty;
    public decimal Desde { get; set; }
    public decimal Hasta { get; set; }
    public decimal Porcentaje { get; set; }
    public string Descripcion { get; set; } = string.Empty;
}

public sealed class CiudadRegistro
{
    public string Codigo { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Departamento { get; set; } = string.Empty;
}

public sealed class UsuarioRegistro
{
    public Guid Id { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string NombreCompleto { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string HashContrasena { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
}

public sealed class ConsecutivoRegistro
{
    public string Codigo { get; set; } = string.Empty;
    public long Valor { get; set; }
}
