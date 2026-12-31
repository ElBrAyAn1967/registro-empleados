using System.Diagnostics.CodeAnalysis;
using RegistroEmpleados.Dominio;

namespace RegistroEmpleados.Aplicacion;

/// <summary>Las cinco operaciones del registro. No sabe de HTTP ni de SQL Server.</summary>
/// <param name="repositorio">Donde se guardan los empleados.</param>
/// <param name="reloj">De dónde sale la fecha de hoy.</param>
public sealed class ServicioEmpleados(IRepositorioEmpleados repositorio, TimeProvider reloj)
{
    public async Task<IReadOnlyList<EmpleadoVista>> ListarAsync(CancellationToken cancelacion)
    {
        var empleados = await repositorio.ListarAsync(cancelacion);

        return [.. empleados.Select(empleado => new EmpleadoVista(empleado))];
    }

    public async Task<Resultado> ObtenerAsync(int id, CancellationToken cancelacion)
    {
        var empleado = await repositorio.BuscarAsync(id, cancelacion);

        return empleado is null ? Resultado.NoExiste : Resultado.Correcto(new EmpleadoVista(empleado));
    }

    public async Task<Resultado> CrearAsync(SolicitudEmpleado solicitud, CancellationToken cancelacion)
    {
        if (!Validar(solicitud, out var datos, out var invalidos))
        {
            return invalidos;
        }

        var empleado = new Empleado(datos);

        return await repositorio.AgregarAsync(empleado, cancelacion) == ResultadoGuardado.Repetido
            ? Resultado.YaExiste
            : Resultado.Correcto(new EmpleadoVista(empleado));
    }

    /// <param name="id">A quién se cambia.</param>
    /// <param name="solicitud">Sus nuevos datos, completos.</param>
    /// <param name="huella">La que tenía cuando la persona lo abrió. Sin ella no se revisa si alguien se adelantó.</param>
    /// <param name="cancelacion">Se activa si quien lo pidió ya no espera.</param>
    public async Task<Resultado> ActualizarAsync(
        int id, SolicitudEmpleado solicitud, string? huella, CancellationToken cancelacion)
    {
        if (!Validar(solicitud, out var datos, out var invalidos))
        {
            return invalidos;
        }

        var empleado = await repositorio.BuscarAsync(id, cancelacion);

        if (empleado is null)
        {
            return Resultado.NoExiste;
        }

        if (EsOtra(huella, empleado))
        {
            return Resultado.CambioAntes(new EmpleadoVista(empleado));
        }

        empleado.Actualizar(datos);

        return await repositorio.ActualizarAsync(empleado, cancelacion) switch
        {
            ResultadoGuardado.Repetido => Resultado.YaExiste,
            ResultadoGuardado.CambioMientrasTanto => await ComoQuedoAsync(id, cancelacion),
            _ => Resultado.Correcto(new EmpleadoVista(empleado)),
        };
    }

    /// <param name="id">A quién se elimina.</param>
    /// <param name="huella">La que tenía cuando la persona lo abrió. Sin ella no se revisa si alguien se adelantó.</param>
    /// <param name="cancelacion">Se activa si quien lo pidió ya no espera.</param>
    public async Task<Resultado> EliminarAsync(int id, string? huella, CancellationToken cancelacion)
    {
        var empleado = await repositorio.BuscarAsync(id, cancelacion);

        if (empleado is null)
        {
            return Resultado.NoExiste;
        }

        if (EsOtra(huella, empleado))
        {
            return Resultado.CambioAntes(new EmpleadoVista(empleado));
        }

        return await repositorio.EliminarAsync(empleado, cancelacion) == ResultadoGuardado.CambioMientrasTanto
            ? await ComoQuedoAsync(id, cancelacion)
            : Resultado.Correcto();
    }

    private bool Validar(
        SolicitudEmpleado solicitud,
        [NotNullWhen(true)] out DatosEmpleado? datos,
        [NotNullWhen(false)] out Resultado? invalidos)
    {
        var hoy = DateOnly.FromDateTime(reloj.GetLocalNow().DateTime);

        var sonValidos = DatosEmpleado.Validar(
            solicitud.Nombre, solicitud.Telefono, solicitud.Puesto, solicitud.FechaIngreso, hoy, out datos, out var errores);

        invalidos = sonValidos
            ? null
            : Resultado.DatosInvalidos(errores.ToDictionary(error => error.Campo, error => error.Mensaje));

        return sonValidos;
    }

    private static bool EsOtra(string? huella, Empleado empleado) =>
        huella is not null && !string.Equals(huella, Huella.De(empleado), StringComparison.Ordinal);

    // Alguien se adelantó justo entre leer y guardar: se dice cómo quedó, o que ya no está.
    private async Task<Resultado> ComoQuedoAsync(int id, CancellationToken cancelacion)
    {
        var actual = await repositorio.BuscarAsync(id, cancelacion);

        return actual is null ? Resultado.NoExiste : Resultado.CambioAntes(new EmpleadoVista(actual));
    }
}
