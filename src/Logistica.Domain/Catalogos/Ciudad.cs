namespace Logistica.Domain.Catalogos;

/// <summary>Ciudad del catálogo (código DANE de 5 dígitos).</summary>
public sealed record Ciudad(string Codigo, string Nombre, string Departamento);
