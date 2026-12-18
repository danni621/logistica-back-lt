using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using Logistica.Application.Puertos.Salida;
using Logistica.Domain.Usuarios;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Logistica.Infrastructure.Seguridad;

public sealed class OpcionesJwt
{
    public const string Seccion = "Jwt";

    [Required] public string Emisor { get; set; } = string.Empty;      // iss
    [Required] public string Audiencia { get; set; } = string.Empty;   // aud

    /// <summary>Clave HMAC. En producción llega de un gestor de secretos (AWS Secrets Manager / Key Vault).</summary>
    [Required, MinLength(32, ErrorMessage = "La clave JWT debe tener al menos 32 caracteres (256 bits) para HS256.")]
    public string Clave { get; set; } = string.Empty;

    [Range(1, 1440)] public int MinutosExpiracion { get; set; } = 60;

    public SymmetricSecurityKey LlaveFirma() => new(Encoding.UTF8.GetBytes(Clave));
}

/// <summary>Claims del token. Nombres cortos estándar (sin mapeo a URIs de Microsoft).</summary>
public static class ClaimsLogistica
{
    public const string Sujeto = JwtRegisteredClaimNames.Sub;
    public const string Usuario = JwtRegisteredClaimNames.UniqueName;
    public const string Nombre = JwtRegisteredClaimNames.Name;
    public const string Rol = "role";
}

public sealed class GeneradorTokenJwt(IOptions<OpcionesJwt> opciones, TimeProvider reloj) : IGeneradorToken
{
    private readonly JsonWebTokenHandler _handler = new();

    public TokenEmitido Generar(Usuario usuario)
    {
        var o = opciones.Value;
        var ahora = reloj.GetUtcNow();
        var expira = ahora.AddMinutes(o.MinutosExpiracion);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = o.Emisor,
            Audience = o.Audiencia,
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = expira.UtcDateTime,
            Subject = new ClaimsIdentity(new Claim[]
            {
                new Claim(ClaimsLogistica.Sujeto, usuario.Id.ToString()),
                new Claim(ClaimsLogistica.Usuario, usuario.NombreUsuario),
                new Claim(ClaimsLogistica.Nombre, usuario.NombreCompleto),
                new Claim(ClaimsLogistica.Rol, usuario.Rol),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            }),
            SigningCredentials = new SigningCredentials(o.LlaveFirma(), SecurityAlgorithms.HmacSha256)
        };

        return new TokenEmitido(_handler.CreateToken(descriptor), expira);
    }
}
