namespace Logistica.Domain.Comun;

/// <summary>
/// Raíz de todas las excepciones controladas del dominio. El adaptador de entrada (API)
/// las traduce a ProblemDetails; el dominio no conoce HTTP.
/// </summary>
public abstract class ExcepcionDominio(string codigo, string mensaje) : Exception(mensaje)
{
    /// <summary>Código estable y legible por máquina (ej. VALOR_DECLARADO_EXCEDIDO).</summary>
    public string Codigo { get; } = codigo;
}

/// <summary>Un dato de entrada no cumple el formato o la obligatoriedad (→ 400).</summary>
public sealed class DatoInvalidoException : ExcepcionDominio
{
    public IReadOnlyDictionary<string, string[]> Errores { get; }

    public DatoInvalidoException(string campo, string mensaje)
        : this(new Dictionary<string, string[]> { [campo] = [mensaje] }) { }

    public DatoInvalidoException(IReadOnlyDictionary<string, string[]> errores)
        : base("DATOS_INVALIDOS", "Uno o más datos de entrada no son válidos.")
        => Errores = errores;
}

/// <summary>Los datos son válidos pero violan una política del negocio (→ 422).</summary>
public class ReglaNegocioException(string codigo, string mensaje) : ExcepcionDominio(codigo, mensaje);

public sealed class ValorDeclaradoExcedidoException(decimal valorDeclarado, decimal tope)
    : ReglaNegocioException(
        "VALOR_DECLARADO_EXCEDIDO",
        $"El valor declarado ({valorDeclarado:N0} COP) supera el tope permitido de {tope:N0} COP. La venta fue bloqueada.")
{
    public decimal ValorDeclarado { get; } = valorDeclarado;
    public decimal Tope { get; } = tope;
}

public sealed class VolumenExcedidoException(decimal volumenM3, decimal limiteM3)
    : ReglaNegocioException(
        "VOLUMEN_EXCEDIDO",
        $"El volumen del paquete ({volumenM3:0.###} m³) excede el límite permitido de {limiteM3:0.###} m³. La venta fue bloqueada.")
{
    public decimal VolumenM3 { get; } = volumenM3;
    public decimal LimiteM3 { get; } = limiteM3;
}

/// <summary>La parametrización almacenada en BD es incoherente o incompleta (→ 500 controlado).</summary>
public sealed class ConfiguracionInvalidaException(string mensaje)
    : ExcepcionDominio("CONFIGURACION_INVALIDA", mensaje);

/// <summary>El recurso solicitado no existe (→ 404).</summary>
public sealed class RecursoNoEncontradoException(string recurso, object clave)
    : ExcepcionDominio("RECURSO_NO_ENCONTRADO", $"{recurso} '{clave}' no existe.");

/// <summary>Usuario o contraseña incorrectos (→ 401).</summary>
public sealed class CredencialesInvalidasException()
    : ExcepcionDominio("CREDENCIALES_INVALIDAS", "Usuario o contraseña incorrectos.");
