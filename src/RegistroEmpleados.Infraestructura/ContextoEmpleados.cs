using Microsoft.EntityFrameworkCore;
using RegistroEmpleados.Dominio;

namespace RegistroEmpleados.Infraestructura;

/// <summary>
/// Cómo se corresponde <see cref="Empleado"/> con la tabla. La tabla la crea base-de-datos/01-esquema-y-datos.sql, que
/// es su única definición; aquí no hay migraciones.
/// </summary>
internal sealed class ContextoEmpleados(DbContextOptions<ContextoEmpleados> opciones) : DbContext(opciones)
{
    public DbSet<Empleado> Empleados => Set<Empleado>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Empleado>(tabla =>
    {
        tabla.ToTable("Empleados", "dbo");
        tabla.HasKey(empleado => empleado.Id);
        tabla.Property(empleado => empleado.Nombre).HasMaxLength(DatosEmpleado.LargoMaximoNombre);
        tabla.Property(empleado => empleado.Telefono).HasMaxLength(20);
        tabla.Property(empleado => empleado.Puesto).HasMaxLength(DatosEmpleado.LargoMaximoPuesto);
        tabla.Property(empleado => empleado.FechaIngreso).HasColumnType("date");
    });
}
