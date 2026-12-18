using Logistica.Application.Contratos;
using Logistica.Domain.Catalogos;
using Logistica.Domain.Comun;
using Logistica.Domain.Envios;

namespace Logistica.Application.Envios;

/// <summary>
/// Revalida en servidor el contrato de entrada (mismas reglas que el frontend) y acumula
/// TODOS los errores por campo antes de construir los objetos de dominio. Si hay errores,
/// lanza <see cref="DatoInvalidoException"/> (→ 400 con el detalle por campo).
/// </summary>
internal sealed class ValidadorEnvio
{
    private readonly Dictionary<string, List<string>> _errores = new(StringComparer.OrdinalIgnoreCase);

    public (Tercero Remitente, Tercero Destinatario, Dimensiones Dimensiones) Validar(
        RegistrarEnvioComando? comando, IReadOnlyCollection<Ciudad> ciudades)
    {
        if (comando is null) throw new DatoInvalidoException("cuerpo", "La solicitud no tiene contenido.");

        var mapaCiudades = ciudades.ToDictionary(c => c.Codigo, StringComparer.OrdinalIgnoreCase);
        ValidarTercero(comando.Remitente, "remitente", mapaCiudades);
        ValidarTercero(comando.Destinatario, "destinatario", mapaCiudades);
        ValidarPaquete(comando.Paquete);
        LanzarSiHayErrores();

        // Con los datos ya validados, la construcción de los objetos de valor no puede fallar por formato.
        return (Construir(comando.Remitente, mapaCiudades), Construir(comando.Destinatario, mapaCiudades),
            new Dimensiones(comando.Paquete.LargoM, comando.Paquete.AnchoM, comando.Paquete.AltoM));
    }

    public Dimensiones ValidarPaqueteSolo(PaqueteDto? paquete)
    {
        ValidarPaquete(paquete);
        LanzarSiHayErrores();
        return new Dimensiones(paquete!.LargoM, paquete.AnchoM, paquete.AltoM);
    }

    private void ValidarTercero(TerceroDto? t, string prefijo, IReadOnlyDictionary<string, Ciudad> ciudades)
    {
        if (t is null) { Error(prefijo, "Es obligatorio."); return; }

        if (!TryTipoDocumento(t.TipoDocumento, out var tipo))
            Error($"{prefijo}.tipoDocumento", "Obligatorio. Valores permitidos: CC, CE, NIT, PA (Pasaporte).");
        else if (string.IsNullOrWhiteSpace(t.NumeroDocumento))
            Error($"{prefijo}.numeroDocumento", "Es obligatorio.");
        else if (!DocumentoIdentidad.EsValido(tipo, t.NumeroDocumento.Trim()))
            Error($"{prefijo}.numeroDocumento", DocumentoIdentidad.MensajeFormato(tipo));

        Nombre(t.PrimerNombre, $"{prefijo}.primerNombre", obligatorio: true);
        Nombre(t.SegundoNombre, $"{prefijo}.segundoNombre", obligatorio: false);
        Nombre(t.PrimerApellido, $"{prefijo}.primerApellido", obligatorio: true);
        Nombre(t.SegundoApellido, $"{prefijo}.segundoApellido", obligatorio: false);

        if (string.IsNullOrWhiteSpace(t.CodigoCiudad) || !ciudades.ContainsKey(t.CodigoCiudad.Trim()))
            Error($"{prefijo}.codigoCiudad", "Obligatorio. Debe ser una ciudad del catálogo.");

        var dir = t.Direccion?.Trim() ?? string.Empty;
        if (dir.Length == 0)
            Error($"{prefijo}.direccion", "Es obligatoria.");
        else if (dir.Length > ReglasFormato.LongitudMaximaDireccion || !ReglasFormato.Direccion().IsMatch(dir))
            Error($"{prefijo}.direccion", "Solo letras, números, espacios y los caracteres # - . ,");

        var tel = t.Telefono?.Trim() ?? string.Empty;
        if (tel.Length == 0)
            Error($"{prefijo}.telefono", "Es obligatorio.");
        else if (!ReglasFormato.Telefono().IsMatch(tel))
            Error($"{prefijo}.telefono", "Solo dígitos, entre 7 y 10, sin letras ni espacios.");
    }

    private void ValidarPaquete(PaqueteDto? p)
    {
        if (p is null) { Error("paquete", "Es obligatorio."); return; }
        if (p.LargoM <= 0) Error("paquete.largoM", "Debe ser mayor que 0.");
        if (p.AnchoM <= 0) Error("paquete.anchoM", "Debe ser mayor que 0.");
        if (p.AltoM <= 0) Error("paquete.altoM", "Debe ser mayor que 0.");
        if (p.PesoKg <= 0) Error("paquete.pesoKg", "Debe ser mayor que 0.");
        if (p.ValorDeclarado <= 0) Error("paquete.valorDeclarado", "Debe ser mayor que 0.");
        // El tope máximo y el volumen NO se validan aquí: son reglas de negocio parametrizadas (→ 422 desde el dominio).
    }

    private void Nombre(string? valor, string campo, bool obligatorio)
    {
        var v = valor?.Trim() ?? string.Empty;
        if (v.Length == 0)
        {
            if (obligatorio) Error(campo, "Es obligatorio.");
            return;
        }
        if (v.Length > ReglasFormato.LongitudMaximaNombre)
            Error(campo, $"Máximo {ReglasFormato.LongitudMaximaNombre} caracteres.");
        else if (!ReglasFormato.SoloLetras().IsMatch(v))
            Error(campo, "Solo se permiten letras (se admiten tildes y ñ), sin números ni símbolos.");
    }

    private static Tercero Construir(TerceroDto t, IReadOnlyDictionary<string, Ciudad> ciudades)
    {
        TryTipoDocumento(t.TipoDocumento, out var tipo);
        var ciudad = ciudades[t.CodigoCiudad.Trim()];
        return new Tercero(
            new DocumentoIdentidad(tipo, t.NumeroDocumento),
            new NombrePersona(t.PrimerNombre, t.SegundoNombre, t.PrimerApellido, t.SegundoApellido),
            ciudad.Codigo, ciudad.Nombre, t.Direccion, t.Telefono);
    }

    internal static bool TryTipoDocumento(string? valor, out TipoDocumento tipo)
    {
        // Mapeo explícito: Enum.TryParse aceptaría "1" o "CC,CE" como valores válidos.
        (var ok, tipo) = valor?.Trim().ToUpperInvariant() switch
        {
            "CC" => (true, TipoDocumento.CC),
            "CE" => (true, TipoDocumento.CE),
            "NIT" => (true, TipoDocumento.NIT),
            "PA" or "PASAPORTE" => (true, TipoDocumento.PA),
            _ => (false, default(TipoDocumento))
        };
        return ok;
    }

    private void Error(string campo, string mensaje)
    {
        if (!_errores.TryGetValue(campo, out var lista)) _errores[campo] = lista = [];
        lista.Add(mensaje);
    }

    private void LanzarSiHayErrores()
    {
        if (_errores.Count > 0)
            throw new DatoInvalidoException(_errores.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }
}
