using System.Collections.ObjectModel;

namespace RegistroEmpleados.Aplicacion;

public enum EstadoOperacion
{
    Correcto,

    /// <summary>Hay datos por corregir. Están en <see cref="Resultado.Errores"/>.</summary>
    DatosInvalidos,

    NoExiste,

    /// <summary>Ya hay alguien con ese nombre, aunque esté escrito en otro orden.</summary>
    YaExiste,

    /// <summary>Otra persona lo cambió antes. <see cref="Resultado.Empleado"/> trae cómo quedó.</summary>
    CambioAntes,
}

/// <summary>
/// Cómo terminó una operación. Lo que puede pasar en un día normal, como que alguien ya no exista, es un resultado; las
/// excepciones quedan para lo inesperado.
/// </summary>
public sealed class Resultado
{
    private Resultado(
        EstadoOperacion estado, EmpleadoVista? empleado = null, IReadOnlyDictionary<string, string>? errores = null)
    {
        Estado = estado;
        Empleado = empleado;
        Errores = errores ?? ReadOnlyDictionary<string, string>.Empty;
    }

    public EstadoOperacion Estado { get; }

    public EmpleadoVista? Empleado { get; }

    /// <summary>Un mensaje por cada campo que hay que corregir.</summary>
    public IReadOnlyDictionary<string, string> Errores { get; }

    internal static Resultado NoExiste { get; } = new(EstadoOperacion.NoExiste);

    internal static Resultado YaExiste { get; } = new(EstadoOperacion.YaExiste);

    internal static Resultado Correcto(EmpleadoVista? empleado = null) => new(EstadoOperacion.Correcto, empleado);

    internal static Resultado CambioAntes(EmpleadoVista actual) => new(EstadoOperacion.CambioAntes, actual);

    internal static Resultado DatosInvalidos(IReadOnlyDictionary<string, string> errores) =>
        new(EstadoOperacion.DatosInvalidos, errores: errores);
}
