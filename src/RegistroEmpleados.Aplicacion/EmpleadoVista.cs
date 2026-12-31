using RegistroEmpleados.Dominio;

namespace RegistroEmpleados.Aplicacion;

/// <summary>Un empleado como se entrega hacia afuera: solo para leer.</summary>
/// <remarks>Es una clase y no un <c>record</c>, para que sus datos personales no se escriban en un registro.</remarks>
public sealed class EmpleadoVista
{
    internal EmpleadoVista(Empleado empleado)
    {
        Id = empleado.Id;
        Nombre = empleado.Nombre;
        Telefono = empleado.Telefono;
        Puesto = empleado.Puesto;
        FechaIngreso = empleado.FechaIngreso;
        Huella = Aplicacion.Huella.De(empleado);
    }

    public int Id { get; }

    public string Nombre { get; }

    public string Telefono { get; }

    public string Puesto { get; }

    public DateOnly FechaIngreso { get; }

    /// <summary>Cambia cuando cambia cualquiera de los datos. Sirve para saber si alguien lo editó mientras tanto.</summary>
    public string Huella { get; }
}
