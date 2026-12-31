using System.Runtime.CompilerServices;
using RegistroEmpleados.Aplicacion;
using RegistroEmpleados.Dominio;

namespace RegistroEmpleados.Unitarias.Aplicacion;

/// <summary>
/// Cumple el contrato del repositorio sin base de datos: entrega copias, compara con lo que se leyó y no guarda
/// repetidos. Que SQL Server cumpla lo mismo se prueba aparte, con uno de verdad.
/// </summary>
internal sealed class RepositorioEnMemoria : IRepositorioEmpleados
{
    private readonly SortedDictionary<int, DatosEmpleado> _filas = [];
    private readonly ConditionalWeakTable<Empleado, DatosEmpleado> _comoSeLeyo = [];
    private int _ultimoId;

    /// <summary>Ocurre justo antes de escribir: aquí «otra persona» se adelanta.</summary>
    public Action? AntesDeGuardar { get; set; }

    public int Escrituras { get; private set; }

    public int Agregar(DatosEmpleado datos)
    {
        _filas.Add(++_ultimoId, datos);
        return _ultimoId;
    }

    public void Cambiar(int id, DatosEmpleado datos) => _filas[id] = datos;

    public void Quitar(int id) => _filas.Remove(id);

    public Task<IReadOnlyList<Empleado>> ListarAsync(CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<Empleado>>([.. _filas.Select(fila => Copia(fila.Key, fila.Value))]);
    }

    public Task<Empleado?> BuscarAsync(int id, CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();
        return Task.FromResult(_filas.TryGetValue(id, out var datos) ? Copia(id, datos) : null);
    }

    public Task<ResultadoGuardado> AgregarAsync(Empleado empleado, CancellationToken cancelacion) =>
        Escribir(null, () => EstaRepetido(empleado), () => PonerId(empleado, Agregar(DatosDe(empleado))), cancelacion);

    public Task<ResultadoGuardado> ActualizarAsync(Empleado empleado, CancellationToken cancelacion) =>
        Escribir(empleado, () => EstaRepetido(empleado), () => Cambiar(empleado.Id, DatosDe(empleado)), cancelacion);

    public Task<ResultadoGuardado> EliminarAsync(Empleado empleado, CancellationToken cancelacion) =>
        Escribir(empleado, () => false, () => Quitar(empleado.Id), cancelacion);

    private Task<ResultadoGuardado> Escribir(
        Empleado? leido, Func<bool> estaRepetido, Action escribir, CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();

        var adelantarse = AntesDeGuardar;
        AntesDeGuardar = null;
        adelantarse?.Invoke();

        if (leido is not null
            && !(_comoSeLeyo.TryGetValue(leido, out var antes) && _filas.TryGetValue(leido.Id, out var ahora) && ReferenceEquals(antes, ahora)))
        {
            return Task.FromResult(ResultadoGuardado.CambioMientrasTanto);
        }

        if (estaRepetido())
        {
            return Task.FromResult(ResultadoGuardado.Repetido);
        }

        escribir();
        Escrituras++;
        return Task.FromResult(ResultadoGuardado.Guardado);
    }

    private bool EstaRepetido(Empleado empleado) => _filas.Any(fila =>
        fila.Key != empleado.Id
        && string.Equals(SinOrden(fila.Value.Nombre), SinOrden(empleado.Nombre), StringComparison.OrdinalIgnoreCase));

    private static string SinOrden(string nombre) =>
        string.Join(' ', nombre.Split(' ').Order(StringComparer.OrdinalIgnoreCase));

    private Empleado Copia(int id, DatosEmpleado datos)
    {
        var empleado = PonerId(new Empleado(datos), id);
        _comoSeLeyo.Add(empleado, datos);
        return empleado;
    }

    private static DatosEmpleado DatosDe(Empleado empleado) =>
        Ejemplos.Datos(empleado.Nombre, empleado.Telefono, empleado.Puesto, empleado.FechaIngreso);

    // La base asigna el Id sin pasar por el dominio, que no deja cambiarlo.
    private static Empleado PonerId(Empleado empleado, int id)
    {
        typeof(Empleado).GetProperty(nameof(Empleado.Id))!.SetValue(empleado, id);
        return empleado;
    }
}
