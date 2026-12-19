using Logistica.Application.CasosDeUso;
using Logistica.Application.Contratos;
using Logistica.Application.Puertos.Salida;
using Logistica.Domain.Catalogos;
using Logistica.Domain.Comun;
using Logistica.Domain.Envios;
using Logistica.Domain.Facturacion;
using Logistica.Domain.Tarifas;
using Logistica.Domain.Usuarios;

namespace Logistica.Application.Tests;

// Dobles de prueba en memoria: demuestran que los casos de uso dependen solo de puertos,
// sin EF Core, sin SQL Server y sin librerías de mocks.

internal sealed class EnviosEnMemoria : IRepositorioEnvios
{
    private long _consecutivo = 1_000_000;
    public List<Envio> Guardados { get; } = [];
    public List<ResolucionFacturacion> Resoluciones { get; } =
    [
        new(1, "18764000001234", "FELE", 1, 5_000, 0, new DateOnly(2026, 1, 1), new DateOnly(2030, 12, 31), true, false),
        new(2, "18764000005678", "FECO", 1, 1_000, 0, new DateOnly(2026, 1, 1), new DateOnly(2030, 12, 31), true, true),
    ];

    public Task<Envio> RegistrarAsync(Envio envio, CancellationToken ct)
    {
        var factura = SelectorResolucion.Emitir(Resoluciones, SelectorResolucion.FechaColombia(envio.FechaRegistro));
        envio.AsignarNumeracion(++_consecutivo, factura);
        Guardados.Add(envio);
        return Task.FromResult(envio);
    }

    public Task<Envio?> ObtenerPorNumeroRemesaAsync(long numero, CancellationToken ct) =>
        Task.FromResult(Guardados.FirstOrDefault(e => e.NumeroRemesa == numero));

    public Task<PaginaResultado<Envio>> ListarAsync(int pagina, int tamano, CancellationToken ct) =>
        Task.FromResult(new PaginaResultado<Envio>(
            Guardados.OrderByDescending(e => e.NumeroRemesa).Skip((pagina - 1) * tamano).Take(tamano).ToList(),
            pagina, tamano, Guardados.Count));
}

internal sealed class ParametrosEnMemoria : IRepositorioParametros
{
    public ParametrosTarifa Actual { get; set; } = new(45_000m, 5m, 2_000m, 1_500_000m, 1.2m, 19m,
    [
        new(0m, 100_000m, 1.0m), new(100_000m, 500_000m, 1.5m), new(500_000m, 750_000m, 2.5m),
        new(750_000m, 1_000_000m, 3.0m), new(1_000_000m, 1_500_000m, 4.0m)
    ]);

    public Task<ParametrosTarifa> ObtenerVigentesAsync(CancellationToken ct) => Task.FromResult(Actual);
}

internal sealed class CiudadesEnMemoria : IRepositorioCiudades
{
    public Task<IReadOnlyList<Ciudad>> ListarAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Ciudad>>(
        [new("11001", "Bogotá D.C.", "Bogotá D.C."), new("05001", "Medellín", "Antioquia")]);
}

public sealed class RegistrarEnvioTests
{
    private readonly EnviosEnMemoria _envios = new();
    private readonly ParametrosEnMemoria _parametros = new();
    private RegistrarEnvio Sut() => new(_envios, _parametros, new CiudadesEnMemoria(), new LiquidadorEnvio(), TimeProvider.System);

    private static TerceroDto Persona(string ciudad = "11001") =>
        new("CC", "1020304050", "María", null, "Peña", "Núñez", ciudad, "Calle 26 # 68C-61", "3001234567");

    private static RegistrarEnvioComando Comando(PaqueteDto? paquete = null) =>
        new(Persona(), Persona("05001"), paquete ?? new PaqueteDto(0.4m, 0.3m, 0.2m, 4m, 80_000m));

    [Fact]
    public async Task El_consecutivo_inicia_en_1000001_y_suma_uno_por_venta()
    {
        var primera = await Sut().EjecutarAsync(Comando(), "operador", CancellationToken.None);
        var segunda = await Sut().EjecutarAsync(Comando(), "operador", CancellationToken.None);

        Assert.Equal(1_000_001, primera.NumeroRemesa);
        Assert.Equal(1_000_002, segunda.NumeroRemesa);
        Assert.Equal("FELE1", primera.Factura!.NumeroFactura);
        Assert.Equal("FELE2", segunda.Factura!.NumeroFactura);
        Assert.Equal("PendienteDian", primera.Factura.Estado);
        Assert.Equal(54_085.50m, primera.Liquidacion.Total);
        Assert.Equal("María Peña Núñez", primera.TitularFactura.NombreCompleto);
        Assert.Equal("Bogotá D.C.", primera.Remitente.Ciudad);
    }

    [Fact]
    public async Task Acumula_todos_los_errores_de_formato_por_campo()
    {
        var malo = new TerceroDto("XX", "", "Juan2", null, "", null, "99999", "Calle <script>", "30 01");
        var comando = new RegistrarEnvioComando(malo, Persona(), new PaqueteDto(0m, 1m, 1m, -1m, 0m));

        var ex = await Assert.ThrowsAsync<DatoInvalidoException>(() =>
            Sut().EjecutarAsync(comando, "operador", CancellationToken.None));

        foreach (var campo in new[]
                 {
                     "remitente.tipoDocumento", "remitente.primerNombre", "remitente.primerApellido",
                     "remitente.codigoCiudad", "remitente.direccion", "remitente.telefono",
                     "paquete.largoM", "paquete.pesoKg", "paquete.valorDeclarado"
                 })
            Assert.True(ex.Errores.ContainsKey(campo), $"Falta el error del campo {campo}");
        Assert.Empty(_envios.Guardados);
    }

    [Fact]
    public async Task No_persiste_ventas_bloqueadas_por_reglas_de_negocio()
    {
        await Assert.ThrowsAsync<ValorDeclaradoExcedidoException>(() =>
            Sut().EjecutarAsync(Comando(new PaqueteDto(0.4m, 0.3m, 0.2m, 4m, 1_500_001m)), "operador", CancellationToken.None));
        await Assert.ThrowsAsync<VolumenExcedidoException>(() =>
            Sut().EjecutarAsync(Comando(new PaqueteDto(1.5m, 1.0m, 0.9m, 4m, 80_000m)), "operador", CancellationToken.None));
        Assert.Empty(_envios.Guardados);
    }

    [Fact]
    public async Task Refleja_de_inmediato_un_cambio_de_parametros_en_bd()
    {
        _parametros.Actual = new ParametrosTarifa(45_000m, 5m, 2_000m, 1_500_000m, 1.2m, 0m, [new(0m, 1_500_000m, 1.0m)]);
        var r = await Sut().EjecutarAsync(Comando(), "operador", CancellationToken.None);
        Assert.Equal(0m, r.Liquidacion.Iva);
        Assert.Equal(45_450m, r.Liquidacion.Total);
    }

    [Fact]
    public async Task Consultar_remesa_inexistente_lanza_no_encontrado()
    {
        var sut = new ConsultarEnvio(_envios);
        await Assert.ThrowsAsync<RecursoNoEncontradoException>(() => sut.EjecutarAsync(999, CancellationToken.None));
    }
}

public sealed class AutenticarUsuarioTests
{
    private sealed class HasherFalso : IHasherContrasena
    {
        public string Hashear(string c) => $"hash:{c}";
        public bool Verificar(string c, string h) => h == $"hash:{c}";
    }

    private sealed class Usuarios(params Usuario[] usuarios) : IRepositorioUsuarios
    {
        public Task<Usuario?> ObtenerPorNombreUsuarioAsync(string n, CancellationToken ct) =>
            Task.FromResult(usuarios.FirstOrDefault(u => u.NombreUsuario == n));
    }

    private sealed class TokenFalso : IGeneradorToken
    {
        public TokenEmitido Generar(Usuario u) => new($"token-{u.NombreUsuario}", DateTimeOffset.UtcNow.AddHours(1));
    }

    private static readonly Usuario Operador = new(Guid.NewGuid(), "operador", "Operador", Roles.Operador, "hash:Clave123*", true);

    [Fact]
    public async Task Emite_token_con_credenciales_validas()
    {
        var sut = new AutenticarUsuario(new Usuarios(Operador), new HasherFalso(), new TokenFalso());
        var sesion = await sut.EjecutarAsync(new LoginComando("operador", "Clave123*"), CancellationToken.None);
        Assert.Equal("token-operador", sesion.Token);
        Assert.Equal(Roles.Operador, sesion.Rol);
    }

    [Theory]
    [InlineData("operador", "incorrecta")]
    [InlineData("noexiste", "Clave123*")]
    public async Task Rechaza_credenciales_invalidas_con_el_mismo_error(string usuario, string clave)
    {
        var sut = new AutenticarUsuario(new Usuarios(Operador), new HasherFalso(), new TokenFalso());
        await Assert.ThrowsAsync<CredencialesInvalidasException>(() =>
            sut.EjecutarAsync(new LoginComando(usuario, clave), CancellationToken.None));
    }
}
