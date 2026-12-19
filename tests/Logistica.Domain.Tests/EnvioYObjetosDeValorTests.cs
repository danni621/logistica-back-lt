using Logistica.Domain.Comun;
using Logistica.Domain.Envios;
using Logistica.Domain.Facturacion;
using Logistica.Domain.Tarifas;

namespace Logistica.Domain.Tests;

public sealed class EnvioYObjetosDeValorTests
{
    private static Tercero Remitente() => new(
        new DocumentoIdentidad(TipoDocumento.CC, "1020304050"),
        new NombrePersona("María", "José", "Peña", "Núñez"),
        "11001", "Bogotá D.C.", "Calle 26 # 68C-61", "3001234567");

    private static Tercero Destinatario() => new(
        new DocumentoIdentidad(TipoDocumento.PA, "AB123456"),
        new NombrePersona("Andrés", null, "Gómez", null),
        "05001", "Medellín", "Carrera 43A # 1-50", "6044445566");

    [Fact]
    public void Registrar_liquida_en_el_dominio_y_la_factura_queda_a_nombre_del_remitente()
    {
        var envio = Envio.Registrar(Remitente(), Destinatario(), 8m, new Dimensiones(0.5m, 0.5m, 0.4m), 600_000m,
            Parametros.PorDefecto(), new LiquidadorEnvio(), DateTimeOffset.UtcNow, "operador");

        Assert.Null(envio.NumeroRemesa);
        Assert.Equal(62_207.25m, envio.Liquidacion.Total);
        Assert.Same(envio.Remitente, envio.TitularFactura);
        Assert.Equal("María José Peña Núñez", envio.TitularFactura.Nombre.NombreCompleto);
    }

    [Fact]
    public void Numero_de_remesa_solo_se_asigna_una_vez()
    {
        var envio = Envio.Registrar(Remitente(), Destinatario(), 4m, new Dimensiones(0.4m, 0.3m, 0.2m), 80_000m,
            Parametros.PorDefecto(), new LiquidadorEnvio(), DateTimeOffset.UtcNow, "operador");

        var factura = new DatosFactura("FELE", 1, "18764000001234", 1, 5000,
            new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31), false, EstadoFactura.PendienteDian);
        envio.AsignarNumeracion(1_000_001, factura);

        Assert.Equal(1_000_001, envio.NumeroRemesa);
        Assert.Equal("FELE1", envio.Factura!.NumeroCompleto);
        Assert.Throws<ReglaNegocioException>(() => envio.AsignarNumeracion(1_000_002, factura));
    }

    [Theory]
    [InlineData("José")]
    [InlineData("Ñusta")]
    [InlineData("Del Carmen")]
    [InlineData("Güiza")]
    public void Nombre_acepta_letras_con_tildes_y_enie(string nombre) =>
        Assert.Equal(nombre, new NombrePersona(nombre, null, "Pérez", null).PrimerNombre);

    [Theory]
    [InlineData("Juan2")]
    [InlineData("Ana$")]
    [InlineData("O'Neil")]
    [InlineData("")]
    [InlineData("   ")]
    public void Nombre_obligatorio_rechaza_numeros_simbolos_o_vacio(string nombre) =>
        Assert.Throws<DatoInvalidoException>(() => new NombrePersona(nombre, null, "Pérez", null));

    [Fact]
    public void Segundo_nombre_y_segundo_apellido_son_opcionales()
    {
        var n = new NombrePersona("Ana", "  ", "Ruiz", null);
        Assert.Null(n.SegundoNombre);
        Assert.Null(n.SegundoApellido);
        Assert.Equal("Ana Ruiz", n.NombreCompleto);
    }

    [Theory]
    [InlineData(TipoDocumento.CC, "1020304050", true)]
    [InlineData(TipoDocumento.CC, "10A0304050", false)]
    [InlineData(TipoDocumento.CE, "456789", true)]
    [InlineData(TipoDocumento.NIT, "900123456-7", true)]
    [InlineData(TipoDocumento.NIT, "900123456", true)]
    [InlineData(TipoDocumento.NIT, "90012", false)]
    [InlineData(TipoDocumento.PA, "AB123456", true)]
    [InlineData(TipoDocumento.PA, "AB-123", false)]
    public void Documento_se_valida_segun_su_tipo(TipoDocumento tipo, string numero, bool valido) =>
        Assert.Equal(valido, DocumentoIdentidad.EsValido(tipo, numero));

    [Theory]
    [InlineData("300 123 4567")]
    [InlineData("30012345a")]
    [InlineData("123")]
    public void Telefono_solo_admite_digitos(string telefono) =>
        Assert.Throws<DatoInvalidoException>(() => new Tercero(
            new DocumentoIdentidad(TipoDocumento.CC, "1020304050"),
            new NombrePersona("Ana", null, "Ruiz", null), "11001", "Bogotá D.C.", "Calle 1 # 2-3", telefono));

    [Theory]
    [InlineData("Calle 26 # 68C-61")]
    [InlineData("Cra. 7 No. 32-16, Apto 501")]
    public void Direccion_admite_numeral_guion_punto_y_coma(string direccion) =>
        Assert.Equal(direccion, new Tercero(
            new DocumentoIdentidad(TipoDocumento.CC, "1020304050"),
            new NombrePersona("Ana", null, "Ruiz", null), "11001", "Bogotá D.C.", direccion, "3001234567").Direccion);
}
