using Logistica.Domain.Comun;

namespace Logistica.Domain.Envios;

public enum TipoDocumento
{
    CC = 1,   // Cédula de ciudadanía
    CE = 2,   // Cédula de extranjería
    NIT = 3,  // Número de identificación tributaria
    PA = 4    // Pasaporte
}

/// <summary>Documento de identidad validado según su tipo.</summary>
public sealed record DocumentoIdentidad
{
    public TipoDocumento Tipo { get; }
    public string Numero { get; }

    public DocumentoIdentidad(TipoDocumento tipo, string numero)
    {
        numero = (numero ?? string.Empty).Trim();
        if (!Enum.IsDefined(tipo))
            throw new DatoInvalidoException("tipoDocumento", "Tipo de documento no soportado.");
        if (!EsValido(tipo, numero))
            throw new DatoInvalidoException("numeroDocumento", MensajeFormato(tipo));
        Tipo = tipo;
        Numero = numero;
    }

    public static bool EsValido(TipoDocumento tipo, string numero) => tipo switch
    {
        TipoDocumento.CC => ReglasFormato.DocumentoCc().IsMatch(numero),
        TipoDocumento.CE => ReglasFormato.DocumentoCe().IsMatch(numero),
        TipoDocumento.NIT => ReglasFormato.DocumentoNit().IsMatch(numero),
        TipoDocumento.PA => ReglasFormato.DocumentoPasaporte().IsMatch(numero),
        _ => false
    };

    public static string MensajeFormato(TipoDocumento tipo) => tipo switch
    {
        TipoDocumento.CC => "La cédula de ciudadanía debe tener entre 6 y 10 dígitos.",
        TipoDocumento.CE => "La cédula de extranjería debe tener entre 6 y 12 dígitos.",
        TipoDocumento.NIT => "El NIT debe tener 9 dígitos y opcionalmente el dígito de verificación (900123456-7).",
        TipoDocumento.PA => "El pasaporte debe tener entre 6 y 15 caracteres alfanuméricos.",
        _ => "Número de documento inválido."
    };
}

/// <summary>Nombre separado en 4 casillas; primer nombre y primer apellido obligatorios.</summary>
public sealed record NombrePersona
{
    public string PrimerNombre { get; }
    public string? SegundoNombre { get; }
    public string PrimerApellido { get; }
    public string? SegundoApellido { get; }

    public NombrePersona(string primerNombre, string? segundoNombre, string primerApellido, string? segundoApellido)
    {
        PrimerNombre = Requerido(primerNombre, "primerNombre");
        SegundoNombre = Opcional(segundoNombre, "segundoNombre");
        PrimerApellido = Requerido(primerApellido, "primerApellido");
        SegundoApellido = Opcional(segundoApellido, "segundoApellido");
    }

    public string NombreCompleto =>
        string.Join(' ', new[] { PrimerNombre, SegundoNombre, PrimerApellido, SegundoApellido }
            .Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string Requerido(string valor, string campo)
    {
        valor = (valor ?? string.Empty).Trim();
        if (valor.Length == 0) throw new DatoInvalidoException(campo, "Es obligatorio.");
        return Validar(valor, campo);
    }

    private static string? Opcional(string? valor, string campo)
    {
        valor = valor?.Trim();
        return string.IsNullOrEmpty(valor) ? null : Validar(valor, campo);
    }

    private static string Validar(string valor, string campo)
    {
        if (valor.Length > ReglasFormato.LongitudMaximaNombre)
            throw new DatoInvalidoException(campo, $"Máximo {ReglasFormato.LongitudMaximaNombre} caracteres.");
        if (!ReglasFormato.SoloLetras().IsMatch(valor))
            throw new DatoInvalidoException(campo, "Solo se permiten letras (se admiten tildes y ñ).");
        return valor;
    }
}

/// <summary>Remitente o destinatario de un envío.</summary>
public sealed record Tercero
{
    public DocumentoIdentidad Documento { get; }
    public NombrePersona Nombre { get; }
    public string CodigoCiudad { get; }
    public string NombreCiudad { get; }
    public string Direccion { get; }
    public string Telefono { get; }

    public Tercero(DocumentoIdentidad documento, NombrePersona nombre, string codigoCiudad, string nombreCiudad,
        string direccion, string telefono)
    {
        Documento = documento ?? throw new DatoInvalidoException("documento", "Es obligatorio.");
        Nombre = nombre ?? throw new DatoInvalidoException("nombre", "Es obligatorio.");

        if (string.IsNullOrWhiteSpace(codigoCiudad) || string.IsNullOrWhiteSpace(nombreCiudad))
            throw new DatoInvalidoException("codigoCiudad", "La ciudad es obligatoria.");

        direccion = (direccion ?? string.Empty).Trim();
        if (direccion.Length == 0)
            throw new DatoInvalidoException("direccion", "Es obligatoria.");
        if (direccion.Length > ReglasFormato.LongitudMaximaDireccion || !ReglasFormato.Direccion().IsMatch(direccion))
            throw new DatoInvalidoException("direccion", "Solo letras, números, espacios y los caracteres # - . ,");

        telefono = (telefono ?? string.Empty).Trim();
        if (!ReglasFormato.Telefono().IsMatch(telefono))
            throw new DatoInvalidoException("telefono", "Solo dígitos, entre 7 y 10, sin espacios.");

        CodigoCiudad = codigoCiudad;
        NombreCiudad = nombreCiudad;
        Direccion = direccion;
        Telefono = telefono;
    }
}
