namespace RegistroEmpleados.Aplicacion;

/// <summary>
/// Lo que alguien pide guardar, tal como lo escribió. Todo puede faltar: decidir si está bien es trabajo del dominio.
/// </summary>
/// <remarks>Es una clase y no un <c>record</c>, para que sus datos personales no se escriban en un registro.</remarks>
public sealed class SolicitudEmpleado
{
    public string? Nombre { get; init; }

    public string? Telefono { get; init; }

    public string? Puesto { get; init; }

    public DateOnly? FechaIngreso { get; init; }
}
