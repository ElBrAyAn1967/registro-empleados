using RegistroEmpleados.Aplicacion;
using RegistroEmpleados.Dominio;
using Xunit;

namespace RegistroEmpleados.Unitarias;

/// <summary>El centro del programa no conoce ni la web ni la base de datos, tampoco a través de un paquete.</summary>
public class CapasPruebas
{
    [Fact]
    public void ElDominio_SoloUsaNet() => Assert.Empty(Ajenos(typeof(Empleado)));

    [Fact]
    public void LaAplicacion_SoloUsaNetYElDominio() =>
        Assert.Equal(["RegistroEmpleados.Dominio"], Ajenos(typeof(ServicioEmpleados)));

    private static IEnumerable<string> Ajenos(Type tipo) => tipo.Assembly.GetReferencedAssemblies()
        .Select(referencia => referencia.Name!)
        .Where(nombre => !nombre.StartsWith("System.", StringComparison.Ordinal));
}
