using Logistica.Domain.Usuarios;

namespace Logistica.Infrastructure.Persistencia.Semilla;

public static class CodigosParametro
{
    public const string TarifaBase = "TARIFA_BASE";
    public const string PesoBaseKg = "PESO_BASE_KG";
    public const string ValorKgAdicional = "VALOR_KG_ADICIONAL";
    public const string TopeValorDeclarado = "TOPE_VALOR_DECLARADO";
    public const string LimiteVolumenM3 = "LIMITE_VOLUMEN_M3";
    public const string PorcentajeIva = "PORCENTAJE_IVA";
}

/// <summary>
/// Valores INICIALES de la carga. Solo se usan para insertar registros que aún no existen;
/// en ejecución el sistema siempre lee la BD (estos valores no participan en ningún cálculo).
/// </summary>
public static class DatosSemilla
{
    public const string ConsecutivoRemesa = "REMESA";

    /// <summary>El consecutivo arranca en 1.000.000 para que la primera venta obtenga 1.000.001.</summary>
    public const long ValorInicialConsecutivo = 1_000_000;

    public static readonly (string Codigo, decimal Valor, string Descripcion)[] Parametros =
    [
        (CodigosParametro.TarifaBase, 45_000m, "Tarifa base fija (COP) hasta el peso base"),
        (CodigosParametro.PesoBaseKg, 5m, "Peso (kg) cubierto por la tarifa base"),
        (CodigosParametro.ValorKgAdicional, 2_000m, "Valor (COP) por cada kg adicional al peso base"),
        (CodigosParametro.TopeValorDeclarado, 1_500_000m, "Valor declarado máximo (COP). Por encima se bloquea la venta"),
        (CodigosParametro.LimiteVolumenM3, 1.2m, "Volumen máximo admitido (m³)"),
        (CodigosParametro.PorcentajeIva, 19m, "Porcentaje de IVA sobre el subtotal"),
    ];

    /// <summary>Rangos (Desde, Hasta] con su porcentaje en puntos (1.5 = 1,5 %).</summary>
    public static readonly (string Codigo, decimal Desde, decimal Hasta, decimal Porcentaje, string Descripcion)[] Rangos =
    [
        ("RVD-01", 0m, 100_000m, 1.0m, "Hasta $100.000"),
        ("RVD-02", 100_000m, 500_000m, 1.5m, "Mayor a $100.000 hasta $500.000"),
        ("RVD-03", 500_000m, 750_000m, 2.5m, "Mayor a $500.000 hasta $750.000"),
        ("RVD-04", 750_000m, 1_000_000m, 3.0m, "Mayor a $750.000 hasta $1.000.000"),
        ("RVD-05", 1_000_000m, 1_500_000m, 4.0m, "Mayor a $1.000.000 hasta $1.500.000"),
    ];

    /// <summary>Capitales de los 32 departamentos + Bogotá D.C. (capital de Cundinamarca). Código DANE.</summary>
    public static readonly (string Codigo, string Nombre, string Departamento)[] Ciudades =
    [
        ("91001", "Leticia", "Amazonas"),
        ("05001", "Medellín", "Antioquia"),
        ("81001", "Arauca", "Arauca"),
        ("08001", "Barranquilla", "Atlántico"),
        ("11001", "Bogotá D.C.", "Bogotá D.C. / Cundinamarca"),
        ("13001", "Cartagena de Indias", "Bolívar"),
        ("15001", "Tunja", "Boyacá"),
        ("17001", "Manizales", "Caldas"),
        ("18001", "Florencia", "Caquetá"),
        ("85001", "Yopal", "Casanare"),
        ("19001", "Popayán", "Cauca"),
        ("20001", "Valledupar", "Cesar"),
        ("27001", "Quibdó", "Chocó"),
        ("23001", "Montería", "Córdoba"),
        ("94001", "Inírida", "Guainía"),
        ("95001", "San José del Guaviare", "Guaviare"),
        ("41001", "Neiva", "Huila"),
        ("44001", "Riohacha", "La Guajira"),
        ("47001", "Santa Marta", "Magdalena"),
        ("50001", "Villavicencio", "Meta"),
        ("52001", "Pasto", "Nariño"),
        ("54001", "Cúcuta", "Norte de Santander"),
        ("86001", "Mocoa", "Putumayo"),
        ("63001", "Armenia", "Quindío"),
        ("66001", "Pereira", "Risaralda"),
        ("88001", "San Andrés", "San Andrés, Providencia y Santa Catalina"),
        ("68001", "Bucaramanga", "Santander"),
        ("70001", "Sincelejo", "Sucre"),
        ("73001", "Ibagué", "Tolima"),
        ("76001", "Cali", "Valle del Cauca"),
        ("97001", "Mitú", "Vaupés"),
        ("99001", "Puerto Carreño", "Vichada"),
    ];

    /// <summary>
    /// Resoluciones DIAN de ejemplo (números ficticios). La principal se consume primero; al agotarse
    /// o vencerse entra la de contingencia. Para la demo, ver database/03_demo_contingencia_dian.sql.
    /// </summary>
    public static readonly (string Resolucion, string Prefijo, long Desde, long Hasta, DateOnly VigenciaDesde,
        DateOnly VigenciaHasta, bool Contingencia, string Descripcion)[] Resoluciones =
    [
        ("18764000001234", "FELE", 1, 5_000, new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31), false,
            "Resolución principal de facturación electrónica"),
        ("18764000005678", "FECO", 1, 1_000, new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31), true,
            "Resolución de contingencia"),
    ];

    /// <summary>Usuarios de prueba. La contraseña se hashea (PBKDF2) antes de insertarse.</summary>
    public static readonly (string Usuario, string Contrasena, string NombreCompleto, string Rol)[] Usuarios =
    [
        ("coordinador", "Logistica2026*", "Coordinador Logístico de Prueba", Roles.Coordinador),
        ("operador", "Logistica2026*", "Operador Logístico de Prueba", Roles.Operador),
    ];
}
