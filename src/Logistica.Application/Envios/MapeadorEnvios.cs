using Logistica.Application.Contratos;
using Logistica.Domain.Envios;
using Logistica.Domain.Facturacion;
using Logistica.Domain.Tarifas;

namespace Logistica.Application.Envios;

internal static class MapeadorEnvios
{
    public static LiquidacionDto ADto(this Liquidacion l) => new(
        l.VolumenM3, l.KgAdicionales, l.ValorBruto, l.PorcentajeValorDeclarado, l.CargoValorDeclarado,
        l.Subtotal, l.PorcentajeIva, l.Iva, l.Total);

    public static TerceroDetalleDto ADto(this Tercero t) => new(
        t.Documento.Tipo.ToString(), t.Documento.Numero,
        t.Nombre.PrimerNombre, t.Nombre.SegundoNombre, t.Nombre.PrimerApellido, t.Nombre.SegundoApellido,
        t.Nombre.NombreCompleto, t.CodigoCiudad, t.NombreCiudad, t.Direccion, t.Telefono);

    public static EnvioDetalleDto ADetalle(this Envio e) => new(
        e.NumeroRemesa ?? 0, e.FechaRegistro, e.UsuarioRegistro,
        e.Remitente.ADto(), e.Destinatario.ADto(),
        new PaqueteDetalleDto(e.Dimensiones.LargoM, e.Dimensiones.AnchoM, e.Dimensiones.AltoM,
            e.Liquidacion.VolumenM3, e.PesoKg, e.ValorDeclarado),
        e.Liquidacion.ADto(),
        e.TitularFactura.ADto(),
        e.Factura?.ADto());

    public static FacturaDto ADto(this DatosFactura f) => new(
        f.NumeroCompleto, f.Prefijo, f.Numero, f.NumeroResolucion, f.RangoDesde, f.RangoHasta,
        f.VigenciaDesde, f.VigenciaHasta, f.EsContingencia, f.Estado.ToString());

    public static EnvioResumenDto AResumen(this Envio e) => new(
        e.NumeroRemesa ?? 0, e.Factura?.NumeroCompleto, e.FechaRegistro,
        e.Remitente.NombreCiudad, e.Remitente.Direccion,
        e.Destinatario.NombreCiudad, e.Destinatario.Direccion,
        e.PesoKg, e.ValorDeclarado, e.Liquidacion.Total);
}
