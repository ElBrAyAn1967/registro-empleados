using RegistroEmpleados.Aplicacion;
using Xunit;

namespace RegistroEmpleados.Integracion;

/// <summary>Las operaciones completas sobre la base real: lo que viaja entre una petición y otra es solo la huella.</summary>
public sealed class ServicioEmpleadosPruebas(BaseDeDatos baseDeDatos) : IAsyncLifetime
{
    private readonly ServiceProvider _servicios = baseDeDatos.Servicios();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await baseDeDatos.AdministrarAsync("DELETE dbo.Empleados;");

    public ValueTask DisposeAsync() => _servicios.DisposeAsync();

    [Fact]
    public async Task ElRecorridoCompleto_ConLaHuellaDeCadaPaso()
    {
        var creado = await Peticion(s => s.CrearAsync(Solicitud("José Ñáñez"), Cancelacion));
        var id = creado.Empleado!.Id;

        // La huella que se dio al crear es la misma que sale al leer de la base.
        var leido = await Peticion(s => s.ObtenerAsync(id, Cancelacion));
        Assert.Equal(creado.Empleado.Huella, leido.Empleado!.Huella);
        Assert.Equal("5512345678", leido.Empleado.Telefono);

        var editado = await Peticion(s => s.ActualizarAsync(id, Solicitud("José Núñez"), leido.Empleado.Huella, Cancelacion));
        Assert.Equal(EstadoOperacion.Correcto, editado.Estado);

        // Quien se quedó con la huella vieja no pisa nada, y recibe cómo está ahora.
        var tarde = await Peticion(s => s.ActualizarAsync(id, Solicitud("Otro Nombre"), leido.Empleado.Huella, Cancelacion));
        Assert.Equal((EstadoOperacion.CambioAntes, "José Núñez"), (tarde.Estado, tarde.Empleado!.Nombre));

        var repetido = await Peticion(s => s.CrearAsync(Solicitud("JOSE NÚÑEZ"), Cancelacion));
        Assert.Equal(EstadoOperacion.YaExiste, repetido.Estado);

        var borradoTarde = await Peticion(s => s.EliminarAsync(id, leido.Empleado.Huella, Cancelacion));
        Assert.Equal(EstadoOperacion.CambioAntes, borradoTarde.Estado);

        var borrado = await Peticion(s => s.EliminarAsync(id, tarde.Empleado.Huella, Cancelacion));
        Assert.Equal(EstadoOperacion.Correcto, borrado.Estado);
        Assert.Equal(EstadoOperacion.NoExiste, (await Peticion(s => s.ObtenerAsync(id, Cancelacion))).Estado);
        Assert.Empty(await Peticion(s => s.ListarAsync(Cancelacion)));
    }

    private static SolicitudEmpleado Solicitud(string nombre) => new()
    {
        Nombre = nombre,
        Telefono = "55 1234 5678",
        Puesto = "Analista",
        FechaIngreso = new DateOnly(2024, 1, 15),
    };

    private async Task<T> Peticion<T>(Func<ServicioEmpleados, Task<T>> hacer)
    {
        await using var ambito = _servicios.CreateAsyncScope();
        return await hacer(new ServicioEmpleados(
            ambito.ServiceProvider.GetRequiredService<IRepositorioEmpleados>(), TimeProvider.System));
    }
}
