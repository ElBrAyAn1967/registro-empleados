using RegistroEmpleados.Dominio;
using Xunit;

namespace RegistroEmpleados.Unitarias.Dominio;

public class EmpleadoPruebas
{
    [Fact]
    public void Nuevo_TomaLosDatos_YTodaviaNoTieneId()
    {
        var empleado = new Empleado(Ejemplos.Datos("Ana López", "5512345678", "Analista", new DateOnly(2024, 1, 15)));

        Assert.Equal(0, empleado.Id);
        Assert.Equal("Ana López", empleado.Nombre);
        Assert.Equal("5512345678", empleado.Telefono);
        Assert.Equal("Analista", empleado.Puesto);
        Assert.Equal(new DateOnly(2024, 1, 15), empleado.FechaIngreso);
    }

    [Fact]
    public void Actualizar_CambiaLosCuatroDatos()
    {
        var empleado = new Empleado(Ejemplos.Datos("Ana López", "5512345678", "Analista", new DateOnly(2024, 1, 15)));

        empleado.Actualizar(Ejemplos.Datos("Eva Paz", "+34910000102", "Gerente", new DateOnly(2025, 6, 1)));

        Assert.Equal("Eva Paz", empleado.Nombre);
        Assert.Equal("+34910000102", empleado.Telefono);
        Assert.Equal("Gerente", empleado.Puesto);
        Assert.Equal(new DateOnly(2025, 6, 1), empleado.FechaIngreso);
    }

    [Fact]
    public void NadieDeFuera_PuedeCrearloOCambiarloSinRevisar()
    {
        var constructor = Assert.Single(typeof(Empleado).GetConstructors());
        Assert.Equal(typeof(DatosEmpleado), Assert.Single(constructor.GetParameters()).ParameterType);

        Assert.Empty(typeof(DatosEmpleado).GetConstructors());
        Assert.All(
            typeof(Empleado).GetProperties().Concat(typeof(DatosEmpleado).GetProperties()),
            propiedad => Assert.Null(propiedad.GetSetMethod()));
    }
}
