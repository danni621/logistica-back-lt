using Logistica.Application.CasosDeUso;
using Logistica.Application.Puertos.Entrada;
using Logistica.Domain.Tarifas;
using Microsoft.Extensions.DependencyInjection;

namespace Logistica.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAplicacion(this IServiceCollection services)
    {
        // Servicio de dominio puro y sin estado → una sola instancia.
        services.AddSingleton<LiquidadorEnvio>();

        // Casos de uso: Scoped porque dependen de repositorios Scoped (DbContext por petición).
        services.AddScoped<IAutenticarUsuario, AutenticarUsuario>();
        services.AddScoped<IObtenerConfiguracionTarifas, ObtenerConfiguracionTarifas>();
        services.AddScoped<IListarCiudades, ListarCiudades>();
        services.AddScoped<ICotizarEnvio, CotizarEnvio>();
        services.AddScoped<IRegistrarEnvio, RegistrarEnvio>();
        services.AddScoped<IConsultarEnvio, ConsultarEnvio>();
        services.AddScoped<IReporteVentas, ReporteVentas>();
        services.AddScoped<IConsultarResoluciones, ConsultarResoluciones>();
        return services;
    }
}
