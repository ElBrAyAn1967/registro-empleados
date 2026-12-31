namespace RegistroEmpleados.Aplicacion;

/// <summary>La base de datos falló por algo que no depende de los datos enviados.</summary>
/// <param name="mensaje">Va al registro. Quien crea la falla cuida que no lleve datos de una persona.</param>
/// <param name="noDisponible">Si es pasajera: la base no contesta, está saturada o no deja entrar.</param>
public sealed class FallaDeBaseException(string mensaje, bool noDisponible) : Exception(mensaje)
{
    public bool NoDisponible { get; } = noDisponible;
}
