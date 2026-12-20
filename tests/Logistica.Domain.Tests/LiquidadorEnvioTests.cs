using Logistica.Domain.Comun;
using Logistica.Domain.Envios;
using Logistica.Domain.Tarifas;

namespace Logistica.Domain.Tests;

internal static class Parametros
{
    /// <summary>Valores de la especificación (los mismos que siembra la BD).</summary>
    public static ParametrosTarifa PorDefecto(decimal? tope = null, decimal? iva = null, decimal? tarifaBase = null,
        IEnumerable<RangoValorDeclarado>? rangos = null) => new(
        tarifaBase: tarifaBase ?? 45_000m,
        pesoBaseKg: 5m,
        valorKgAdicional: 2_000m,
        topeValorDeclarado: tope ?? 1_500_000m,
        limiteVolumenM3: 1.2m,
        porcentajeIva: iva ?? 19m,
        rangos: rangos ??
        [
            new(0m, 100_000m, 1.0m),
            new(100_000m, 500_000m, 1.5m),
            new(500_000m, 750_000m, 2.5m),
            new(750_000m, 1_000_000m, 3.0m),
            new(1_000_000m, 1_500_000m, 4.0m),
        ]);
}

public sealed class LiquidadorEnvioTests
{
    private readonly LiquidadorEnvio _sut = new();

    // ----- Los 3 escenarios oficiales de la prueba (sección 4) -----
    [Theory]
    [InlineData("4", "0.4", "0.3", "0.2", "80000", "0.024", "45000", "1.0", "450", "45450", "8635.50", "54085.50")]
    [InlineData("8", "0.5", "0.5", "0.4", "600000", "0.100", "51000", "2.5", "1275", "52275", "9932.25", "62207.25")]
    [InlineData("15", "1.0", "1.0", "1.0", "1200000", "1.000", "65000", "4.0", "2600", "67600", "12844.00", "80444.00")]
    public void Liquida_los_tres_ejemplos_oficiales_con_exactitud(
        string peso, string l, string a, string h, string valorDeclarado,
        string volumenEsperado, string brutoEsperado, string porcentajeEsperado, string cargoEsperado,
        string subtotalEsperado, string ivaEsperado, string totalEsperado)
    {
        var r = _sut.Liquidar(D(peso), new Dimensiones(D(l), D(a), D(h)), D(valorDeclarado), Parametros.PorDefecto());

        Assert.Equal(D(volumenEsperado), r.VolumenM3);
        Assert.Equal(D(brutoEsperado), r.ValorBruto);
        Assert.Equal(D(porcentajeEsperado), r.PorcentajeValorDeclarado);
        Assert.Equal(D(cargoEsperado), r.CargoValorDeclarado);
        Assert.Equal(D(subtotalEsperado), r.Subtotal);
        Assert.Equal(D(ivaEsperado), r.Iva);
        Assert.Equal(D(totalEsperado), r.Total);
    }

    // ----- Valor bruto por peso -----
    [Theory]
    [InlineData("0.1", "45000")]   // mínimo positivo → tarifa base
    [InlineData("5", "45000")]     // exactamente el peso base
    [InlineData("5.01", "47000")]  // una fracción de kg adicional se cobra como kg completo
    [InlineData("6", "47000")]
    [InlineData("6.5", "49000")]
    [InlineData("10", "55000")]
    [InlineData("5.3", "47000")]
    public void Calcula_valor_bruto_por_peso(string peso, string esperado)
    {
        var r = _sut.Liquidar(D(peso), Caja(), 50_000m, Parametros.PorDefecto());
        Assert.Equal(D(esperado), r.ValorBruto);
    }

    // ----- Límites de los rangos de valor declarado (Desde, Hasta] -----
    [Theory]
    [InlineData("1", "1.0")]
    [InlineData("100000", "1.0")]
    [InlineData("100001", "1.5")]
    [InlineData("500000", "1.5")]
    [InlineData("500000.01", "2.5")]
    [InlineData("750000", "2.5")]
    [InlineData("1000000", "3.0")]
    [InlineData("1000001", "4.0")]
    [InlineData("1500000", "4.0")]   // el tope exacto SÍ se permite
    public void Aplica_el_porcentaje_del_rango_correcto(string valorDeclarado, string porcentajeEsperado)
    {
        var r = _sut.Liquidar(4m, Caja(), D(valorDeclarado), Parametros.PorDefecto());
        Assert.Equal(D(porcentajeEsperado), r.PorcentajeValorDeclarado);
    }

    // ----- Escenarios de rechazo obligatorios -----
    [Theory]
    [InlineData("1500001")]
    [InlineData("1500000.01")]
    [InlineData("9999999")]
    public void Bloquea_la_venta_si_el_valor_declarado_supera_el_tope(string valorDeclarado)
    {
        var ex = Assert.Throws<ValorDeclaradoExcedidoException>(() =>
            _sut.Liquidar(4m, Caja(), D(valorDeclarado), Parametros.PorDefecto()));
        Assert.Equal("VALOR_DECLARADO_EXCEDIDO", ex.Codigo);
        Assert.IsAssignableFrom<ReglaNegocioException>(ex);
    }

    [Fact]
    public void Bloquea_la_venta_si_el_volumen_supera_el_limite_ejemplo_oficial_1_35_m3()
    {
        var ex = Assert.Throws<VolumenExcedidoException>(() =>
            _sut.Liquidar(4m, new Dimensiones(1.5m, 1.0m, 0.9m), 80_000m, Parametros.PorDefecto()));
        Assert.Equal(1.35m, ex.VolumenM3);
        Assert.Equal("VOLUMEN_EXCEDIDO", ex.Codigo);
    }

    [Fact]
    public void Bloquea_desde_1_21_m3_y_permite_exactamente_1_2_m3()
    {
        Assert.Throws<VolumenExcedidoException>(() =>
            _sut.Liquidar(4m, new Dimensiones(1.1m, 1.1m, 1.0m), 80_000m, Parametros.PorDefecto())); // 1.21
        var ok = _sut.Liquidar(4m, new Dimensiones(1.2m, 1.0m, 1.0m), 80_000m, Parametros.PorDefecto());   // 1.20
        Assert.Equal(1.2m, ok.VolumenM3);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Rechaza_peso_o_valor_declarado_no_positivo(string valor)
    {
        Assert.Throws<DatoInvalidoException>(() => _sut.Liquidar(D(valor), Caja(), 50_000m, Parametros.PorDefecto()));
        Assert.Throws<DatoInvalidoException>(() => _sut.Liquidar(4m, Caja(), D(valor), Parametros.PorDefecto()));
    }

    [Fact]
    public void Rechaza_dimensiones_no_positivas()
    {
        Assert.Throws<DatoInvalidoException>(() => new Dimensiones(0m, 1m, 1m));
        Assert.Throws<DatoInvalidoException>(() => new Dimensiones(1m, -1m, 1m));
    }

    // ----- Parametrización: el cálculo depende solo de los parámetros recibidos (BD) -----
    [Fact]
    public void Usa_los_parametros_modificados_sin_recompilar()
    {
        var modificados = Parametros.PorDefecto(iva: 0m, tarifaBase: 50_000m,
            rangos: [new(0m, 1_500_000m, 10m)]);

        var r = _sut.Liquidar(4m, Caja(), 80_000m, modificados);

        Assert.Equal(50_000m, r.ValorBruto);
        Assert.Equal(5_000m, r.CargoValorDeclarado);
        Assert.Equal(0m, r.Iva);
        Assert.Equal(55_000m, r.Total);
    }

    [Fact]
    public void Si_se_sube_el_tope_sin_rango_que_lo_cubra_falla_con_configuracion_invalida()
    {
        var p = Parametros.PorDefecto(tope: 2_000_000m);
        Assert.Throws<ConfiguracionInvalidaException>(() => _sut.Liquidar(4m, Caja(), 1_800_000m, p));
    }

    [Fact]
    public void Rechaza_parametrizacion_incoherente()
    {
        Assert.Throws<ConfiguracionInvalidaException>(() => Parametros.PorDefecto(rangos: []));
        Assert.Throws<ConfiguracionInvalidaException>(() => Parametros.PorDefecto(rangos: [new(100m, 50m, 1m)]));
        Assert.Throws<ConfiguracionInvalidaException>(() => Parametros.PorDefecto(tarifaBase: 0m));
    }

    private static Dimensiones Caja() => new(0.4m, 0.3m, 0.2m);

    private static decimal D(string valor) => decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);
}
