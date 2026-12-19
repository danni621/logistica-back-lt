using Logistica.Infrastructure.Persistencia.Modelos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Infrastructure.Persistencia;

public sealed class LogisticaDbContext(DbContextOptions<LogisticaDbContext> options) : DbContext(options)
{
    public DbSet<EnvioRegistro> Envios => Set<EnvioRegistro>();
    public DbSet<ParametroRegistro> Parametros => Set<ParametroRegistro>();
    public DbSet<RangoValorDeclaradoRegistro> RangosValorDeclarado => Set<RangoValorDeclaradoRegistro>();
    public DbSet<CiudadRegistro> Ciudades => Set<CiudadRegistro>();
    public DbSet<UsuarioRegistro> Usuarios => Set<UsuarioRegistro>();
    public DbSet<ConsecutivoRegistro> Consecutivos => Set<ConsecutivoRegistro>();
    public DbSet<ResolucionFacturacionRegistro> Resoluciones => Set<ResolucionFacturacionRegistro>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema("dbo");

        mb.Entity<EnvioRegistro>(e =>
        {
            e.ToTable("Envios");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.NumeroRemesa).IsUnique();
            e.Property(x => x.UsuarioRegistro).HasMaxLength(50).IsRequired();

            e.Property(x => x.PesoKg).HasPrecision(10, 3);
            e.Property(x => x.LargoM).HasPrecision(10, 3);
            e.Property(x => x.AnchoM).HasPrecision(10, 3);
            e.Property(x => x.AltoM).HasPrecision(10, 3);
            e.Property(x => x.VolumenM3).HasPrecision(18, 6);
            e.Property(x => x.KgAdicionales).HasPrecision(10, 3);
            e.Property(x => x.PorcentajeValorDeclarado).HasPrecision(9, 4);
            e.Property(x => x.PorcentajeIva).HasPrecision(9, 4);
            foreach (var dinero in new[] { nameof(EnvioRegistro.ValorDeclarado), nameof(EnvioRegistro.ValorBruto),
                         nameof(EnvioRegistro.CargoValorDeclarado), nameof(EnvioRegistro.Subtotal),
                         nameof(EnvioRegistro.Iva), nameof(EnvioRegistro.Total) })
                e.Property<decimal>(dinero).HasPrecision(18, 2);

            e.OwnsOne(x => x.Remitente, t => ConfigurarTercero(t, "Remitente"));
            e.OwnsOne(x => x.Destinatario, t => ConfigurarTercero(t, "Destinatario"));
            e.Property(x => x.FacturaPrefijo).HasMaxLength(4).IsRequired();
            e.Property(x => x.FacturaResolucion).HasMaxLength(30).IsRequired();
            e.Property(x => x.FacturaEstado).HasMaxLength(20).IsRequired();
            e.HasIndex(x => new { x.FacturaPrefijo, x.FacturaNumero }).IsUnique(); // nunca dos facturas con el mismo número
            e.Navigation(x => x.Remitente).IsRequired();
            e.Navigation(x => x.Destinatario).IsRequired();
        });

        mb.Entity<ParametroRegistro>(e =>
        {
            e.ToTable("ParametrosNegocio");
            e.HasKey(x => x.Codigo);
            e.Property(x => x.Codigo).HasMaxLength(50);
            e.Property(x => x.Valor).HasPrecision(18, 4);
            e.Property(x => x.Descripcion).HasMaxLength(200);
        });

        mb.Entity<RangoValorDeclaradoRegistro>(e =>
        {
            e.ToTable("RangosValorDeclarado");
            e.HasKey(x => x.Codigo);
            e.Property(x => x.Codigo).HasMaxLength(20);
            e.Property(x => x.Desde).HasPrecision(18, 2);
            e.Property(x => x.Hasta).HasPrecision(18, 2);
            e.Property(x => x.Porcentaje).HasPrecision(9, 4);
            e.Property(x => x.Descripcion).HasMaxLength(200);
        });

        mb.Entity<CiudadRegistro>(e =>
        {
            e.ToTable("Ciudades");
            e.HasKey(x => x.Codigo);
            e.Property(x => x.Codigo).HasMaxLength(5).IsFixedLength();
            e.Property(x => x.Nombre).HasMaxLength(80).IsRequired();
            e.Property(x => x.Departamento).HasMaxLength(80).IsRequired();
        });

        mb.Entity<UsuarioRegistro>(e =>
        {
            e.ToTable("Usuarios");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.NombreUsuario).IsUnique();
            e.Property(x => x.NombreUsuario).HasMaxLength(50).IsRequired();
            e.Property(x => x.NombreCompleto).HasMaxLength(150).IsRequired();
            e.Property(x => x.Rol).HasMaxLength(30).IsRequired();
            e.Property(x => x.HashContrasena).HasMaxLength(300).IsRequired();
        });

        mb.Entity<ResolucionFacturacionRegistro>(e =>
        {
            e.ToTable("ResolucionesFacturacion", t =>
            {
                t.HasCheckConstraint("CK_Resolucion_Rango", "[RangoDesde] > 0 AND [RangoHasta] >= [RangoDesde]");
                t.HasCheckConstraint("CK_Resolucion_Consecutivo",
                    "[UltimoNumeroUsado] >= [RangoDesde] - 1 AND [UltimoNumeroUsado] <= [RangoHasta]");
            });
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.NumeroResolucion).IsUnique();
            e.Property(x => x.NumeroResolucion).HasMaxLength(30).IsRequired();
            e.Property(x => x.Prefijo).HasMaxLength(4).IsRequired();
            e.Property(x => x.Descripcion).HasMaxLength(200);
        });

        mb.Entity<ConsecutivoRegistro>(e =>
        {
            e.ToTable("Consecutivos");
            e.HasKey(x => x.Codigo);
            e.Property(x => x.Codigo).HasMaxLength(30);
        });
    }

    private static void ConfigurarTercero<T>(OwnedNavigationBuilder<T, TerceroRegistro> t, string prefijo) where T : class
    {
        t.Property(x => x.TipoDocumento).HasColumnName($"{prefijo}TipoDocumento").HasMaxLength(5).IsRequired();
        t.Property(x => x.NumeroDocumento).HasColumnName($"{prefijo}NumeroDocumento").HasMaxLength(20).IsRequired();
        t.Property(x => x.PrimerNombre).HasColumnName($"{prefijo}PrimerNombre").HasMaxLength(50).IsRequired();
        t.Property(x => x.SegundoNombre).HasColumnName($"{prefijo}SegundoNombre").HasMaxLength(50);
        t.Property(x => x.PrimerApellido).HasColumnName($"{prefijo}PrimerApellido").HasMaxLength(50).IsRequired();
        t.Property(x => x.SegundoApellido).HasColumnName($"{prefijo}SegundoApellido").HasMaxLength(50);
        t.Property(x => x.CodigoCiudad).HasColumnName($"{prefijo}CodigoCiudad").HasMaxLength(5).IsFixedLength().IsRequired();
        t.Property(x => x.NombreCiudad).HasColumnName($"{prefijo}Ciudad").HasMaxLength(80).IsRequired();
        t.Property(x => x.Direccion).HasColumnName($"{prefijo}Direccion").HasMaxLength(120).IsRequired();
        t.Property(x => x.Telefono).HasColumnName($"{prefijo}Telefono").HasMaxLength(10).IsRequired();
    }
}
