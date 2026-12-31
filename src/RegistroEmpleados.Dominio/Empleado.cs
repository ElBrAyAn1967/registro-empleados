namespace RegistroEmpleados.Dominio;

/// <summary>
/// Una persona que trabaja en la empresa. Solo se crea o se cambia con <see cref="DatosEmpleado"/>, que ya vienen
/// revisados: un empleado con datos inválidos no puede existir.
/// </summary>
public sealed class Empleado
{
    // Lo usa la base de datos al leer una fila.
    private Empleado(int id, string nombre, string telefono, string puesto, DateOnly fechaIngreso)
    {
        Id = id;
        Nombre = nombre;
        Telefono = telefono;
        Puesto = puesto;
        FechaIngreso = fechaIngreso;
    }

    public Empleado(DatosEmpleado datos)
        : this(0, datos.Nombre, datos.Telefono, datos.Puesto, datos.FechaIngreso)
    {
    }

    /// <summary>Lo asigna la base de datos. Vale 0 mientras no se ha guardado.</summary>
    public int Id { get; private set; }

    public string Nombre { get; private set; }

    public string Telefono { get; private set; }

    public string Puesto { get; private set; }

    public DateOnly FechaIngreso { get; private set; }

    public void Actualizar(DatosEmpleado datos)
    {
        Nombre = datos.Nombre;
        Telefono = datos.Telefono;
        Puesto = datos.Puesto;
        FechaIngreso = datos.FechaIngreso;
    }
}
