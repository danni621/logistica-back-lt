namespace Logistica.Domain.Usuarios;

public static class Roles
{
    public const string Operador = "Operador";
    public const string Coordinador = "Coordinador";
}

/// <summary>Usuario del sistema. Solo guarda el hash de la contraseña, nunca el texto plano.</summary>
public sealed record Usuario(Guid Id, string NombreUsuario, string NombreCompleto, string Rol, string HashContrasena, bool Activo);
