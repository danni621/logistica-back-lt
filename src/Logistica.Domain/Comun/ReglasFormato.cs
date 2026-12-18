using System.Text.RegularExpressions;

namespace Logistica.Domain.Comun;

/// <summary>
/// Patrones de formato del negocio. Viven en el dominio para que la validación
/// del contrato de entrada (Application) y los invariantes de los objetos de valor
/// usen exactamente la misma regla. El frontend replica estos mismos patrones.
/// </summary>
public static partial class ReglasFormato
{
    // Solo letras (con tildes, diéresis y ñ). Admite un espacio interno para nombres compuestos ("De la").
    [GeneratedRegex(@"^[A-Za-zÁÉÍÓÚáéíóúÜüÑñ]+( [A-Za-zÁÉÍÓÚáéíóúÜüÑñ]+)*$")]
    public static partial Regex SoloLetras();

    [GeneratedRegex(@"^\d+$")]
    public static partial Regex SoloDigitos();

    // Dirección colombiana: letras, dígitos, espacio y los símbolos # - . ,
    [GeneratedRegex(@"^[A-Za-z0-9ÁÉÍÓÚáéíóúÜüÑñ#\-\., ]+$")]
    public static partial Regex Direccion();

    [GeneratedRegex(@"^\d{6,10}$")]
    public static partial Regex DocumentoCc();

    [GeneratedRegex(@"^\d{6,12}$")]
    public static partial Regex DocumentoCe();

    // NIT de 9 dígitos con dígito de verificación opcional (900123456 o 900123456-7)
    [GeneratedRegex(@"^\d{9}(-?\d)?$")]
    public static partial Regex DocumentoNit();

    [GeneratedRegex(@"^[A-Za-z0-9]{6,15}$")]
    public static partial Regex DocumentoPasaporte();

    [GeneratedRegex(@"^\d{7,10}$")]
    public static partial Regex Telefono();

    public const int LongitudMaximaNombre = 50;
    public const int LongitudMaximaDireccion = 120;
}
