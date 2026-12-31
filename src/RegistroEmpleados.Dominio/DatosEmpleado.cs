using System.Diagnostics.CodeAnalysis;

namespace RegistroEmpleados.Dominio;

/// <summary>
/// Los datos de un empleado, ya limpios y revisados. Es el único lugar de la aplicación donde viven las reglas.
/// La tabla Empleados tiene las mismas, como última barrera (base-de-datos/01-esquema-y-datos.sql).
/// </summary>
/// <remarks>Es una clase y no un <c>record</c> a propósito: un record escribiría los datos personales en un registro.</remarks>
public sealed class DatosEmpleado
{
    public const int LargoMaximoNombre = 120;
    public const int LargoMaximoPuesto = 80;

    private const int DigitosMexico = 10;
    private const int DigitosMinimos = 10;
    private const int DigitosMaximos = 15;
    private const string PrefijoMexico = "+52";

    private static readonly DateOnly _primeraFecha = new(1900, 1, 1);

    private DatosEmpleado(string nombre, string telefono, string puesto, DateOnly fechaIngreso)
    {
        Nombre = nombre;
        Telefono = telefono;
        Puesto = puesto;
        FechaIngreso = fechaIngreso;
    }

    public string Nombre { get; }

    /// <summary>10 dígitos si es de México; «+» y de 10 a 15 dígitos si es de otro país.</summary>
    public string Telefono { get; }

    public string Puesto { get; }

    public DateOnly FechaIngreso { get; }

    /// <summary>
    /// Limpia y revisa los cuatro datos. Devuelve todos los errores juntos, uno por campo, para que la persona los
    /// corrija de una vez. La fecha actual se recibe, para que la regla se pueda probar en cualquier día.
    /// </summary>
    public static bool Validar(
        string? nombre,
        string? telefono,
        string? puesto,
        DateOnly? fechaIngreso,
        DateOnly hoy,
        [NotNullWhen(true)] out DatosEmpleado? datos,
        out IReadOnlyList<ErrorDeCampo> errores)
    {
        var encontrados = new List<ErrorDeCampo>();

        var nombreLimpio = Texto.Limpiar(nombre);
        var telefonoLimpio = LimpiarTelefono(telefono);
        var puestoLimpio = Texto.Limpiar(puesto);

        Anotar(nameof(Nombre), RevisarNombre(nombreLimpio));
        Anotar(nameof(Telefono), RevisarTelefono(telefonoLimpio));
        Anotar(nameof(Puesto), RevisarPuesto(puestoLimpio));
        Anotar(nameof(FechaIngreso), RevisarFecha(fechaIngreso, hoy));

        errores = encontrados;
        datos = encontrados.Count == 0 && fechaIngreso is { } fecha
            ? new DatosEmpleado(nombreLimpio, telefonoLimpio, puestoLimpio, fecha)
            : null;

        return datos is not null;

        void Anotar(string campo, string? mensaje)
        {
            if (mensaje is not null)
            {
                encontrados.Add(new ErrorDeCampo(campo, mensaje));
            }
        }
    }

    private static string? RevisarNombre(string nombre) => nombre switch
    {
        "" => "El nombre es obligatorio.",
        { Length: > LargoMaximoNombre } => $"El nombre admite hasta {LargoMaximoNombre} caracteres.",
        _ when !Texto.EsLetra(nombre[0]) => "El nombre empieza con una letra.",
        _ when !Texto.SoloTiene(nombre, " .'-") => "El nombre solo admite letras, espacios, puntos, guiones y apóstrofos.",
        _ when nombre.Contains("--", StringComparison.Ordinal) => "El nombre no lleva dos guiones seguidos.",
        _ => null,
    };

    private static string? RevisarPuesto(string puesto) => puesto switch
    {
        "" => "El puesto es obligatorio.",
        { Length: > LargoMaximoPuesto } => $"El puesto admite hasta {LargoMaximoPuesto} caracteres.",
        _ when !Texto.EsLetra(puesto[0]) && !char.IsAsciiDigit(puesto[0]) => "El puesto empieza con una letra o un número.",
        _ when !Texto.SoloTiene(puesto, " .,/&()+#-0123456789") =>
            "El puesto solo admite letras, números, espacios y los signos . , / & ( ) + # -",
        _ when puesto.Contains("--", StringComparison.Ordinal) => "El puesto no lleva dos guiones seguidos.",
        _ => null,
    };

    // Una sola forma de guardarlo, para que todos se lean y se busquen igual.
    private static string LimpiarTelefono(string? telefono)
    {
        var limpio = string.Concat(Texto.Limpiar(telefono).Where(signo => signo is not (' ' or '-' or '(' or ')')));

        return limpio.StartsWith(PrefijoMexico, StringComparison.Ordinal)
            && limpio.Length == PrefijoMexico.Length + DigitosMexico
                ? limpio[PrefijoMexico.Length..]
                : limpio;
    }

    private static string? RevisarTelefono(string telefono)
    {
        if (telefono.Length == 0)
        {
            return "El teléfono es obligatorio.";
        }

        var esDeOtroPais = telefono[0] == '+';
        var digitos = esDeOtroPais ? telefono[1..] : telefono;

        if (!digitos.All(char.IsAsciiDigit))
        {
            return "El teléfono solo admite números, espacios, guiones, paréntesis y un + al inicio.";
        }

        if (esDeOtroPais && !telefono.StartsWith(PrefijoMexico, StringComparison.Ordinal))
        {
            return digitos.Length is >= DigitosMinimos and <= DigitosMaximos && digitos[0] != '0'
                ? null
                : "El teléfono de otro país lleva + y de 10 a 15 dígitos, con su clave.";
        }

        return !esDeOtroPais && digitos.Length == DigitosMexico
            ? null
            : "El teléfono de México lleva 10 dígitos. Si es de otro país, empieza con + y su clave.";
    }

    // Hasta un año adelante, para contratos ya firmados.
    private static string? RevisarFecha(DateOnly? fecha, DateOnly hoy)
    {
        if (fecha is null)
        {
            return "La fecha de ingreso es obligatoria.";
        }

        return fecha < _primeraFecha || fecha > hoy.AddYears(1)
            ? "La fecha de ingreso va de 1900 a un año después de hoy."
            : null;
    }
}
