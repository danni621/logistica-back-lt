using System.Security.Cryptography;
using Logistica.Application.Puertos.Salida;

namespace Logistica.Infrastructure.Seguridad;

/// <summary>
/// Hash de contraseñas con PBKDF2-HMAC-SHA512 y sal aleatoria por usuario.
/// Formato almacenado: PBKDF2-SHA512.{iteraciones}.{salBase64}.{hashBase64}
/// (autodescriptivo: permite subir iteraciones en el futuro sin invalidar hashes antiguos).
/// </summary>
public sealed class HasherPbkdf2 : IHasherContrasena
{
    private const string Prefijo = "PBKDF2-SHA512";
    private const int Iteraciones = 210_000; // recomendación OWASP para PBKDF2-HMAC-SHA512
    private const int BytesSal = 16;
    private const int BytesHash = 32;

    public string Hashear(string contrasena)
    {
        ArgumentException.ThrowIfNullOrEmpty(contrasena);
        var sal = RandomNumberGenerator.GetBytes(BytesSal);
        var hash = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, Iteraciones, HashAlgorithmName.SHA512, BytesHash);
        return $"{Prefijo}.{Iteraciones}.{Convert.ToBase64String(sal)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verificar(string contrasena, string hashAlmacenado)
    {
        if (string.IsNullOrEmpty(contrasena) || string.IsNullOrEmpty(hashAlmacenado)) return false;

        var partes = hashAlmacenado.Split('.');
        if (partes.Length != 4 || partes[0] != Prefijo || !int.TryParse(partes[1], out var iteraciones)) return false;

        try
        {
            var sal = Convert.FromBase64String(partes[2]);
            var esperado = Convert.FromBase64String(partes[3]);
            var calculado = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, iteraciones, HashAlgorithmName.SHA512, esperado.Length);
            // Comparación en tiempo constante: evita ataques de temporización.
            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
