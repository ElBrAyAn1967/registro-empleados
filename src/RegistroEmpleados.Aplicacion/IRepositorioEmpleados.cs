using RegistroEmpleados.Dominio;

namespace RegistroEmpleados.Aplicacion;

public enum ResultadoGuardado
{
    Guardado,

    /// <summary>Ya hay alguien con ese nombre, aunque esté escrito en otro orden. No se guardó nada.</summary>
    Repetido,

    /// <summary>La fila ya no es como se leyó, o ya no está. No se guardó nada.</summary>
    CambioMientrasTanto,
}

/// <summary>
/// Lo que las operaciones necesitan de donde se guardan los empleados, sin saber que es SQL Server. Quien lo cumpla
/// responde con un <see cref="ResultadoGuardado"/> lo que puede pasar, y con una excepción lo que no debería.
/// </summary>
public interface IRepositorioEmpleados
{
    /// <summary>Todos, ordenados por Id.</summary>
    Task<IReadOnlyList<Empleado>> ListarAsync(CancellationToken cancelacion);

    /// <summary>Lo que hay guardado en este momento, nunca una copia anterior. <c>null</c> si no existe.</summary>
    Task<Empleado?> BuscarAsync(int id, CancellationToken cancelacion);

    /// <summary>Guarda uno nuevo y le asigna su Id.</summary>
    Task<ResultadoGuardado> AgregarAsync(Empleado empleado, CancellationToken cancelacion);

    /// <summary>Guarda los cambios de uno que se obtuvo con <see cref="BuscarAsync"/>, solo si nadie lo cambió desde entonces.</summary>
    Task<ResultadoGuardado> ActualizarAsync(Empleado empleado, CancellationToken cancelacion);

    /// <summary>Elimina uno que se obtuvo con <see cref="BuscarAsync"/>, solo si nadie lo cambió desde entonces.</summary>
    Task<ResultadoGuardado> EliminarAsync(Empleado empleado, CancellationToken cancelacion);
}
