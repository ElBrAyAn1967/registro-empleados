using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RegistroEmpleados.Aplicacion;
using RegistroEmpleados.Dominio;

namespace RegistroEmpleados.Infraestructura;

/// <summary>Guarda los empleados en SQL Server. Todo dato viaja como parámetro, nunca dentro del texto de la consulta.</summary>
internal sealed class RepositorioEmpleados(ContextoEmpleados contexto) : IRepositorioEmpleados
{
    // La columna Nombre no distingue acentos ni mayúsculas, para no repetir personas. Para saber si alguien cambió la fila
    // sí importan: corregir «Lopez» por «López» también es un cambio.
    private const string LetraPorLetra = "Latin1_General_100_BIN2";

    // Errores de SQL Server: https://learn.microsoft.com/sql/relational-databases/errors-events/
    private const int TiempoAgotado = -2;
    private const int Interbloqueo = 1205;
    private const int Repetido = 2601;

    // De 17 en adelante, la falla es del servidor (sin memoria, sin espacio, conexión rota) y no de la orden.
    private const byte GravedadDelServidor = 17;

    public Task<IReadOnlyList<Empleado>> ListarAsync(CancellationToken cancelacion) => EjecutarAsync<IReadOnlyList<Empleado>>(
        async () => await contexto.Empleados.AsNoTracking().OrderBy(empleado => empleado.Id).ToListAsync(cancelacion),
        cancelacion);

    public Task<Empleado?> BuscarAsync(int id, CancellationToken cancelacion)
    {
        // Sin esto, EF devolvería lo que ya leyó en esta petición y no lo que hay ahora en la tabla.
        contexto.ChangeTracker.Clear();

        return EjecutarAsync(
            () => contexto.Empleados.SingleOrDefaultAsync(empleado => empleado.Id == id, cancelacion), cancelacion);
    }

    public Task<ResultadoGuardado> AgregarAsync(Empleado empleado, CancellationToken cancelacion)
    {
        contexto.ChangeTracker.Clear();
        contexto.Empleados.Add(empleado);

        return GuardarAsync(() => contexto.SaveChangesAsync(cancelacion), cancelacion);
    }

    public Task<ResultadoGuardado> ActualizarAsync(Empleado empleado, CancellationToken cancelacion) =>
        GuardarAsync(
            () => ComoSeLeyo(empleado).ExecuteUpdateAsync(fila => fila
                .SetProperty(guardado => guardado.Nombre, empleado.Nombre)
                .SetProperty(guardado => guardado.Telefono, empleado.Telefono)
                .SetProperty(guardado => guardado.Puesto, empleado.Puesto)
                .SetProperty(guardado => guardado.FechaIngreso, empleado.FechaIngreso), cancelacion),
            cancelacion);

    public Task<ResultadoGuardado> EliminarAsync(Empleado empleado, CancellationToken cancelacion) =>
        GuardarAsync(() => ComoSeLeyo(empleado).ExecuteDeleteAsync(cancelacion), cancelacion);

    /// <summary>
    /// La fila, solo si sigue exactamente como se leyó. Buscarla y escribirla es una sola orden para SQL Server, así que
    /// nadie puede adelantarse en medio.
    /// </summary>
    private IQueryable<Empleado> ComoSeLeyo(Empleado empleado)
    {
        var leido = contexto.Entry(empleado);
        var id = empleado.Id;
        var nombre = leido.Property(e => e.Nombre).OriginalValue;
        var telefono = leido.Property(e => e.Telefono).OriginalValue;
        var puesto = leido.Property(e => e.Puesto).OriginalValue;
        var fechaIngreso = leido.Property(e => e.FechaIngreso).OriginalValue;

        return contexto.Empleados.Where(fila => fila.Id == id
            && EF.Functions.Collate(fila.Nombre, LetraPorLetra) == nombre
            && EF.Functions.Collate(fila.Telefono, LetraPorLetra) == telefono
            && EF.Functions.Collate(fila.Puesto, LetraPorLetra) == puesto
            && fila.FechaIngreso == fechaIngreso);
    }

    private Task<ResultadoGuardado> GuardarAsync(Func<Task<int>> guardar, CancellationToken cancelacion) => EjecutarAsync(
        async () =>
        {
            try
            {
                return await guardar() == 0 ? ResultadoGuardado.CambioMientrasTanto : ResultadoGuardado.Guardado;
            }
            catch (Exception error) when (DeSql(error)?.Number == Repetido)
            {
                // Solo hay un índice único de este tipo: el de los nombres (ver 01-esquema-y-datos.sql).
                return ResultadoGuardado.Repetido;
            }
        },
        cancelacion);

    /// <summary>
    /// Todo lo que se le pide a la base pasa por aquí. Si falla, de esta capa solo sale el número del error: el mensaje de
    /// SQL Server puede repetir los datos de una persona.
    /// </summary>
    private async Task<T> EjecutarAsync<T>(Func<Task<T>> orden, CancellationToken cancelacion)
    {
        await AbrirAsync(cancelacion);

        try
        {
            return await orden();
        }
        catch (Exception error) when (DeSql(error) is { } sql)
        {
            // Cancelar una orden en curso también llega como error de SQL.
            cancelacion.ThrowIfCancellationRequested();

            throw new FallaDeBaseException(
                $"SQL Server no completó la orden: error {sql.Number}.",
                noDisponible: sql.Number is TiempoAgotado or Interbloqueo || sql.Class >= GravedadDelServidor);
        }
    }

    // Al abrir todavía no viaja ningún dato personal, así que aquí el mensaje sí se conserva: dice qué corregir.
    private async Task AbrirAsync(CancellationToken cancelacion)
    {
        try
        {
            await contexto.Database.OpenConnectionAsync(cancelacion);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            cancelacion.ThrowIfCancellationRequested();

            throw new FallaDeBaseException($"No se pudo abrir la conexión. {error.Message}", noDisponible: true);
        }
    }

    private static SqlException? DeSql(Exception? error) =>
        error is null ? null : error as SqlException ?? DeSql(error.InnerException);
}
