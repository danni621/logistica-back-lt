using Logistica.Domain.Comun;

namespace Logistica.Domain.Tarifas;

/// <summary>
/// Rango (Desde, Hasta] de valor declarado con su porcentaje de recargo.
/// El porcentaje se expresa en puntos (1.5 = 1,5 %), tal como se edita en la BD.
/// </summary>
public sealed record RangoValorDeclarado(decimal Desde, decimal Hasta, decimal Porcentaje)
{
    public bool Contiene(decimal valor) => valor > Desde && valor <= Hasta;
}

/// <summary>
/// Fotografía de la parametrización tarifaria leída de la BD en el momento de liquidar.
/// No hay valores quemados: si cambian en BD, la siguiente liquidación los usa.
/// </summary>
public sealed record ParametrosTarifa
{
    public decimal TarifaBase { get; }
    public decimal PesoBaseKg { get; }
    public decimal ValorKgAdicional { get; }
    public decimal TopeValorDeclarado { get; }
    public decimal LimiteVolumenM3 { get; }
    public decimal PorcentajeIva { get; }
    public IReadOnlyList<RangoValorDeclarado> Rangos { get; }

    public ParametrosTarifa(decimal tarifaBase, decimal pesoBaseKg, decimal valorKgAdicional,
        decimal topeValorDeclarado, decimal limiteVolumenM3, decimal porcentajeIva,
        IEnumerable<RangoValorDeclarado> rangos)
    {
        if (tarifaBase <= 0 || pesoBaseKg <= 0 || valorKgAdicional < 0 || topeValorDeclarado <= 0
            || limiteVolumenM3 <= 0 || porcentajeIva < 0)
            throw new ConfiguracionInvalidaException("Los parámetros tarifarios en BD tienen valores fuera de rango.");

        var ordenados = (rangos ?? []).OrderBy(r => r.Desde).ToList();
        if (ordenados.Count == 0)
            throw new ConfiguracionInvalidaException("No hay rangos de valor declarado configurados.");
        if (ordenados.Any(r => r.Hasta <= r.Desde || r.Porcentaje < 0))
            throw new ConfiguracionInvalidaException("Existe un rango de valor declarado mal formado (Hasta <= Desde o % negativo).");

        TarifaBase = tarifaBase;
        PesoBaseKg = pesoBaseKg;
        ValorKgAdicional = valorKgAdicional;
        TopeValorDeclarado = topeValorDeclarado;
        LimiteVolumenM3 = limiteVolumenM3;
        PorcentajeIva = porcentajeIva;
        Rangos = ordenados;
    }
}
