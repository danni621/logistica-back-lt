using Logistica.Domain.Comun;

namespace Logistica.Domain.Envios;

/// <summary>Medidas del paquete en metros. El volumen se calcula, nunca se recibe del cliente.</summary>
public sealed record Dimensiones
{
    public decimal LargoM { get; }
    public decimal AnchoM { get; }
    public decimal AltoM { get; }

    public Dimensiones(decimal largoM, decimal anchoM, decimal altoM)
    {
        LargoM = Positivo(largoM, "largo");
        AnchoM = Positivo(anchoM, "ancho");
        AltoM = Positivo(altoM, "alto");
    }

    public decimal VolumenM3 => LargoM * AnchoM * AltoM;

    private static decimal Positivo(decimal valor, string campo) =>
        valor > 0 ? valor : throw new DatoInvalidoException(campo, "Debe ser mayor que 0.");
}
