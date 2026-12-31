using RegistroEmpleados.Dominio;
using Xunit;

namespace RegistroEmpleados.Unitarias;

internal static class Ejemplos
{
    public static readonly DateOnly Hoy = new(2026, 12, 30);

    public static DatosEmpleado Datos(
        string nombre = "Ana López", string telefono = "5512345678", string puesto = "Analista", DateOnly? fecha = null)
    {
        DatosEmpleado.Validar(nombre, telefono, puesto, fecha ?? new DateOnly(2024, 1, 15), Hoy, out var datos, out _);
        return Assert.IsType<DatosEmpleado>(datos);
    }
}
