using Logistica.Application.Puertos.Salida;
using Logistica.Infrastructure.Persistencia;
using Logistica.Infrastructure.Persistencia.Repositorios;
using Logistica.Infrastructure.Persistencia.Semilla;
using Logistica.Infrastructure.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Logistica.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfraestructura(this IServiceCollection services, IConfiguration config)
    {
        var cadena = config.GetConnectionString("Logistica")
                     ?? throw new InvalidOperationException("Falta la cadena de conexión 'ConnectionStrings:Logistica'.");

        // DbContext: Scoped (una unidad de trabajo por petición HTTP).
        services.AddDbContext<LogisticaDbContext>(o => o.UseSqlServer(cadena, sql =>
            sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null)));

        // Adaptadores de persistencia: Scoped, comparten el DbContext de la petición.
        services.AddScoped<IRepositorioEnvios, RepositorioEnvios>();
        services.AddScoped<IRepositorioParametros, RepositorioParametros>();
        services.AddScoped<IRepositorioCiudades, RepositorioCiudades>();
        services.AddScoped<IRepositorioUsuarios, RepositorioUsuarios>();
        services.AddScoped<IRepositorioResoluciones, RepositorioResoluciones>();
        services.AddScoped<SembradorDatos>();

        // Adaptadores sin estado: Singleton.
        services.AddSingleton<IHasherContrasena, HasherPbkdf2>();
        services.AddSingleton<IGeneradorToken, GeneradorTokenJwt>();
        services.AddSingleton(TimeProvider.System);

        services.AddOptions<OpcionesJwt>()
            .Bind(config.GetSection(OpcionesJwt.Seccion))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Crea/actualiza el esquema y ejecuta el seeding idempotente al arrancar.
    /// Si el proyecto tiene migraciones las aplica; si no, crea el esquema desde el modelo.
    /// Reintenta mientras SQL Server termina de iniciar (útil con docker compose).
    /// </summary>
    public static async Task InicializarBaseDatosAsync(this IServiceProvider proveedor, CancellationToken ct = default)
    {
        await using var scope = proveedor.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LogisticaDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("InicializacionBD");

        for (var intento = 1; ; intento++)
        {
            try
            {
                if (db.Database.GetMigrations().Any())
                    await db.Database.MigrateAsync(ct);
                else
                    await db.Database.EnsureCreatedAsync(ct);
                break;
            }
            catch (Exception ex) when (intento < 6)
            {
                logger.LogWarning(ex, "BD no disponible (intento {Intento}/6). Reintentando en 5 s...", intento);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }

        await scope.ServiceProvider.GetRequiredService<SembradorDatos>().SembrarAsync(ct);
    }
}
