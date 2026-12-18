using Logistica.Domain.Comun;
using Logistica.Domain.Envios;

namespace Logistica.Domain.Tarifas;

/// <summary>Resultado inmutable de liquidar un envío. Todos los valores en COP con 2 decimales.</summary>
public sealed record Liquidacion(
    decimal VolumenM3,
    decimal KgAdicionales,
    decimal ValorBruto,
    decimal PorcentajeValorDeclarado,
    decimal CargoValorDeclarado,
    decimal Subtotal,
    decimal PorcentajeIva,
    decimal Iva,
    decimal Total);

/// <summary>
/// Servicio de dominio puro (sin estado, sin E/S). Aplica, en este orden:
/// 1) control volumétrico, 2) tope de valor declarado, 3) valor bruto por peso,
/// 4) recargo por valor declarado sobre el bruto, 5) IVA sobre el subtotal.
/// </summary>
public sealed class LiquidadorEnvio
{
    public Liquidacion Liquidar(decimal pesoKg, Dimensiones dimensiones, decimal valorDeclarado, ParametrosTarifa p)
    {
        ArgumentNullException.ThrowIfNull(dimensiones);
        ArgumentNullException.ThrowIfNull(p);

        if (pesoKg <= 0) throw new DatoInvalidoException("pesoKg", "El peso debe ser mayor que 0.");
        if (valorDeclarado <= 0) throw new DatoInvalidoException("valorDeclarado", "El valor declarado debe ser mayor que 0.");

        // 1) Control volumétrico
        var volumen = dimensiones.VolumenM3;
        if (volumen > p.LimiteVolumenM3)
            throw new VolumenExcedidoException(volumen, p.LimiteVolumenM3);

        // 2) Tope de valor declarado
        if (valorDeclarado > p.TopeValorDeclarado)
            throw new ValorDeclaradoExcedidoException(valorDeclarado, p.TopeValorDeclarado);

        // 3) Valor bruto: base fija hasta el peso base; cada kg (o fracción) que exceda se cobra completo.
        var kgAdicionales = pesoKg > p.PesoBaseKg ? Math.Ceiling(pesoKg - p.PesoBaseKg) : 0m;
        var valorBruto = p.TarifaBase + kgAdicionales * p.ValorKgAdicional;

        // 4) Recargo por valor declarado (sobre el valor bruto)
        var rango = p.Rangos.FirstOrDefault(r => r.Contiene(valorDeclarado))
            ?? throw new ConfiguracionInvalidaException(
                $"No existe un rango de recargo configurado que cubra el valor declarado {valorDeclarado:N0} COP.");
        var cargo = Redondear(valorBruto * rango.Porcentaje / 100m);

        // 5) IVA discriminado sobre el subtotal
        var subtotal = valorBruto + cargo;
        var iva = Redondear(subtotal * p.PorcentajeIva / 100m);

        return new Liquidacion(
            VolumenM3: volumen,
            KgAdicionales: kgAdicionales,
            ValorBruto: Redondear(valorBruto),
            PorcentajeValorDeclarado: rango.Porcentaje,
            CargoValorDeclarado: cargo,
            Subtotal: Redondear(subtotal),
            PorcentajeIva: p.PorcentajeIva,
            Iva: iva,
            Total: Redondear(subtotal + iva));
    }

    private static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}
