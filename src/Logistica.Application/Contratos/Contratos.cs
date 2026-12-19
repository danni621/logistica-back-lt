namespace Logistica.Application.Contratos;

// ---------- Entrada ----------

/// <summary>Datos de remitente o destinatario tal como llegan del formulario.</summary>
public sealed record TerceroDto(
    string TipoDocumento,
    string NumeroDocumento,
    string PrimerNombre,
    string? SegundoNombre,
    string PrimerApellido,
    string? SegundoApellido,
    string CodigoCiudad,
    string Direccion,
    string Telefono);

public sealed record PaqueteDto(decimal LargoM, decimal AnchoM, decimal AltoM, decimal PesoKg, decimal ValorDeclarado);

public sealed record RegistrarEnvioComando(TerceroDto Remitente, TerceroDto Destinatario, PaqueteDto Paquete);

public sealed record LoginComando(string Usuario, string Contrasena);

// ---------- Salida ----------

public sealed record SesionDto(string Token, DateTimeOffset ExpiraEn, string Usuario, string NombreCompleto, string Rol);

public sealed record LiquidacionDto(
    decimal VolumenM3,
    decimal KgAdicionales,
    decimal ValorBruto,
    decimal PorcentajeValorDeclarado,
    decimal CargoValorDeclarado,
    decimal Subtotal,
    decimal PorcentajeIva,
    decimal Iva,
    decimal Total);

public sealed record TerceroDetalleDto(
    string TipoDocumento,
    string NumeroDocumento,
    string PrimerNombre,
    string? SegundoNombre,
    string PrimerApellido,
    string? SegundoApellido,
    string NombreCompleto,
    string CodigoCiudad,
    string Ciudad,
    string Direccion,
    string Telefono);

public sealed record PaqueteDetalleDto(decimal LargoM, decimal AnchoM, decimal AltoM, decimal VolumenM3, decimal PesoKg, decimal ValorDeclarado);

/// <summary>Numeración DIAN impresa en la factura.</summary>
public sealed record FacturaDto(
    string NumeroFactura,
    string Prefijo,
    long Numero,
    string NumeroResolucion,
    long RangoDesde,
    long RangoHasta,
    DateOnly VigenciaDesde,
    DateOnly VigenciaHasta,
    bool EsContingencia,
    string Estado);

/// <summary>Detalle completo: alimenta la confirmación, la remesa (guía) y la factura.</summary>
public sealed record EnvioDetalleDto(
    long NumeroRemesa,
    DateTimeOffset FechaRegistro,
    string UsuarioRegistro,
    TerceroDetalleDto Remitente,
    TerceroDetalleDto Destinatario,
    PaqueteDetalleDto Paquete,
    LiquidacionDto Liquidacion,
    TerceroDetalleDto TitularFactura,
    FacturaDto? Factura);

/// <summary>Fila del grid de reporte de ventas.</summary>
public sealed record EnvioResumenDto(
    long NumeroRemesa,
    string? NumeroFactura,
    DateTimeOffset FechaRegistro,
    string CiudadOrigen,
    string DireccionOrigen,
    string CiudadDestino,
    string DireccionDestino,
    decimal PesoKg,
    decimal ValorDeclarado,
    decimal Total);

public sealed record PaginaResultado<T>(IReadOnlyList<T> Items, int Pagina, int TamanoPagina, int TotalRegistros);

public sealed record RangoValorDeclaradoDto(decimal Desde, decimal Hasta, decimal Porcentaje);

/// <summary>Parámetros vigentes expuestos al frontend para el pre-cálculo reactivo (sin valores quemados).</summary>
public sealed record ConfiguracionTarifasDto(
    decimal TarifaBase,
    decimal PesoBaseKg,
    decimal ValorKgAdicional,
    decimal TopeValorDeclarado,
    decimal LimiteVolumenM3,
    decimal PorcentajeIva,
    IReadOnlyList<RangoValorDeclaradoDto> RangosValorDeclarado);

public sealed record CiudadDto(string Codigo, string Nombre, string Departamento);

/// <summary>Estado de una resolución DIAN para el tablero del coordinador.</summary>
public sealed record ResolucionEstadoDto(
    string NumeroResolucion,
    string Prefijo,
    long RangoDesde,
    long RangoHasta,
    long UltimoNumeroUsado,
    long Disponibles,
    decimal PorcentajeConsumo,
    DateOnly VigenciaDesde,
    DateOnly VigenciaHasta,
    bool Activa,
    bool EsContingencia,
    string Estado,
    bool Alerta);
