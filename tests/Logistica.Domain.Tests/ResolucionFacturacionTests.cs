using Logistica.Domain.Comun;
using Logistica.Domain.Facturacion;

namespace Logistica.Domain.Tests;

public sealed class ResolucionFacturacionTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 18);

    private static ResolucionFacturacion Principal(long ultimo = 0, bool activa = true, DateOnly? hasta = null) =>
        new(1, "18764000001234", "FELE", 1, 5_000, ultimo, new DateOnly(2026, 1, 1),
            hasta ?? new DateOnly(2027, 12, 31), activa, esContingencia: false);

    private static ResolucionFacturacion Contingencia(long ultimo = 0) =>
        new(2, "18764000005678", "FECO", 1, 1_000, ultimo, new DateOnly(2026, 1, 1),
            new DateOnly(2027, 12, 31), activa: true, esContingencia: true);

    [Fact]
    public void Usa_la_principal_y_consume_en_orden()
    {
        var principal = Principal();
        var resoluciones = new[] { Contingencia(), principal };

        var primera = SelectorResolucion.Emitir(resoluciones, Hoy);
        var segunda = SelectorResolucion.Emitir(resoluciones, Hoy);

        Assert.Equal("FELE1", primera.NumeroCompleto);
        Assert.Equal("FELE2", segunda.NumeroCompleto);
        Assert.False(primera.EsContingencia);
        Assert.Equal(EstadoFactura.PendienteDian, primera.Estado);
        Assert.Equal(2, principal.UltimoNumeroUsado);
    }

    [Fact]
    public void Emite_el_ultimo_numero_autorizado_y_luego_entra_la_contingencia()
    {
        var resoluciones = new[] { Principal(ultimo: 4_999), Contingencia() };

        Assert.Equal("FELE5000", SelectorResolucion.Emitir(resoluciones, Hoy).NumeroCompleto);
        var siguiente = SelectorResolucion.Emitir(resoluciones, Hoy);

        Assert.Equal("FECO1", siguiente.NumeroCompleto);
        Assert.True(siguiente.EsContingencia);
    }

    [Fact]
    public void Si_la_principal_esta_vencida_entra_la_contingencia() =>
        Assert.True(SelectorResolucion.Emitir([Principal(hasta: new DateOnly(2026, 12, 17)), Contingencia()], Hoy).EsContingencia);

    [Fact]
    public void Si_la_principal_se_desactiva_entra_la_contingencia() =>
        Assert.True(SelectorResolucion.Emitir([Principal(activa: false), Contingencia()], Hoy).EsContingencia);

    [Fact]
    public void Sin_ninguna_resolucion_disponible_bloquea_la_venta()
    {
        var ex = Assert.Throws<SinResolucionVigenteException>(() =>
            SelectorResolucion.Emitir([Principal(ultimo: 5_000), Contingencia(ultimo: 1_000)], Hoy));
        Assert.Equal("SIN_RESOLUCION_VIGENTE", ex.Codigo);
    }

    [Fact]
    public void Alerta_al_superar_el_90_por_ciento_de_consumo()
    {
        Assert.False(Principal(ultimo: 4_499).RequiereAlerta);
        Assert.True(Principal(ultimo: 4_500).RequiereAlerta);
    }

    [Fact]
    public void La_vigencia_se_evalua_en_hora_de_colombia()
    {
        // 31-dic-2027 23:30 en Bogotá = 1-ene-2028 04:30 UTC: todavía es el último día de vigencia.
        var instante = new DateTimeOffset(2028, 1, 1, 4, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2027, 12, 31), SelectorResolucion.FechaColombia(instante));
    }

    [Theory]
    [InlineData("", 1, 10, 0)]
    [InlineData("PREFIJO", 1, 10, 0)]
    [InlineData("FE", 10, 1, 0)]
    [InlineData("FE", 1, 10, 11)]
    public void Rechaza_resoluciones_mal_parametrizadas(string prefijo, long desde, long hasta, long ultimo) =>
        Assert.Throws<ConfiguracionInvalidaException>(() => new ResolucionFacturacion(
            9, "R1", prefijo, desde, hasta, ultimo, Hoy, Hoy, true, false));
}
