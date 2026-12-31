using RegistroEmpleados.Dominio;
using Xunit;

namespace RegistroEmpleados.Unitarias.Dominio;

public class DatosEmpleadoPruebas
{
    private const string Nombre = "Ana López";
    private const string Telefono = "5512345678";
    private const string Puesto = "Analista";

    private const string LargoDeMas =
        "Zutano Zutano Zutano Zutano Zutano Zutano Zutano Zutano Zutano "
        + "Zutano Zutano Zutano Zutano Zutano Zutano Zutano Zutano Zutano";

    private static readonly DateOnly _hoy = new(2026, 12, 30);
    private static readonly DateOnly _ingreso = new(2024, 2, 29);
    private static readonly string[] _personales = ["Zutano", "Paz", "98765", "1812"];

    [Fact]
    public void DatosCorrectos_SeAceptanComoEstan()
    {
        var datos = Aceptar(Nombre, Telefono, Puesto, _ingreso);

        Assert.Equal((Nombre, Telefono, Puesto, _ingreso), (datos.Nombre, datos.Telefono, datos.Puesto, datos.FechaIngreso));
    }

    [Theory]
    [InlineData("Íñigo Ñáñez Güemes")]
    [InlineData("Rory O'Farrill")]
    [InlineData("Ana-Sofía Ma. del Río")]
    [InlineData("Łukasz Ørsted Šimić")]
    [InlineData("Nguyễn Thị Hoa")]
    [InlineData("X")]
    public void Nombre_DePersonasReales_SeAcepta(string nombre) =>
        Assert.Equal(nombre, Aceptar(nombre: nombre).Nombre);

    [Theory]
    [InlineData("  Ana   López ", "Ana López")]
    [InlineData("Ana\tLópez\r\n", "Ana López")]
    [InlineData("Ana\u00A0López", "Ana López")]
    [InlineData("Ana Lo\u0301pez", "Ana López")]
    [InlineData("Rory O’Farrill", "Rory O'Farrill")]
    [InlineData("Ana–Sofía", "Ana-Sofía")]
    public void Nombre_PegadoDeOtroPrograma_SeLimpia(string escrito, string guardado) =>
        Assert.Equal(guardado, Aceptar(nombre: escrito).Nombre);

    [Theory]
    [InlineData("12345")]
    [InlineData("Ana3")]
    [InlineData("-Ana")]
    [InlineData("@ana")]
    [InlineData("Ana--Paz")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("x'); DROP TABLE Empleados;--")]
    [InlineData("=1+1")]
    [InlineData("Ana\u200BPaz")]
    [InlineData("Ana\u202EPaz")]
    [InlineData("Ana 😀")]
    [InlineData("Анна")]
    [InlineData("Ana\0Paz")]
    public void Nombre_ConLoQueNoDebeEntrar_SeRechaza(string nombre) =>
        Rechazar(nameof(DatosEmpleado.Nombre), nombre: nombre);

    [Fact]
    public void TextoConMedioEmoji_SeRechazaSinFallar()
    {
        var partido = "Ana" + '\uD83D';

        Rechazar(nameof(DatosEmpleado.Nombre), nombre: partido);
        Rechazar(nameof(DatosEmpleado.Telefono), telefono: partido);
        Rechazar(nameof(DatosEmpleado.Puesto), puesto: partido);
    }

    [Fact]
    public void NingunCaracter_HaceFallarLaRevision()
    {
        for (var codigo = 0; codigo <= char.MaxValue; codigo++)
        {
            var texto = $"A{(char)codigo}b";

            var fallo = Record.Exception(() => DatosEmpleado.Validar(texto, texto, texto, _ingreso, _hoy, out _, out _));

            Assert.True(fallo is null, $"U+{codigo:X4}: {fallo?.GetType().Name}");
        }
    }

    [Theory]
    [InlineData(120, true)]
    [InlineData(121, false)]
    public void Nombre_RespetaSuLargo(int largo, bool seAcepta) =>
        Assert.Equal(seAcepta, SeAcepta(nombre: new string('ñ', largo)));

    [Theory]
    [InlineData(80, true)]
    [InlineData(81, false)]
    public void Puesto_RespetaSuLargo(int largo, bool seAcepta) =>
        Assert.Equal(seAcepta, SeAcepta(puesto: new string('ñ', largo)));

    [Theory]
    [InlineData("5512345678", "5512345678")]
    [InlineData("55 1234 5678", "5512345678")]
    [InlineData("(55) 1234-5678", "5512345678")]
    [InlineData("+52 55 1234 5678", "5512345678")]
    [InlineData("+52 (55) 1234 - 5678", "5512345678")]
    [InlineData("+34 910 000 102", "+34910000102")]
    [InlineData("+45 1234 5678", "+4512345678")]
    [InlineData("+123456789012345", "+123456789012345")]
    public void Telefono_SeGuardaEnUnaSolaForma(string escrito, string guardado) =>
        Assert.Equal(guardado, Aceptar(telefono: escrito).Telefono);

    [Theory]
    [InlineData("hola")]
    [InlineData("+-- ()()--")]
    [InlineData("551234567")]
    [InlineData("55123456789")]
    [InlineData("52 55 1234 5678")]
    [InlineData("+52 55 1234 567")]
    [InlineData("+52 55 1234 56789")]
    [InlineData("55+12345678")]
    [InlineData("++5512345678")]
    [InlineData("+")]
    [InlineData("+0123456789")]
    [InlineData("+123456789")]
    [InlineData("+1234567890123456")]
    [InlineData("55.1234.5678")]
    [InlineData("5512345678 ext 2")]
    [InlineData("٥٥١٢٣٤٥٦٧٨")]
    public void Telefono_Incorrecto_SeRechaza(string telefono) =>
        Rechazar(nameof(DatosEmpleado.Telefono), telefono: telefono);

    [Theory]
    [InlineData("QA")]
    [InlineData("Desarrollador C# Jr.")]
    [InlineData("Compras / Almacén (turno 2)")]
    [InlineData("I+D, R&D")]
    [InlineData("2do. encargado")]
    public void Puesto_Real_SeAcepta(string puesto) => Assert.Equal(puesto, Aceptar(puesto: puesto).Puesto);

    [Theory]
    [InlineData("#QA")]
    [InlineData("QA=1")]
    [InlineData("QA*")]
    [InlineData("QA's")]
    [InlineData("QA--1")]
    [InlineData("QA;")]
    [InlineData("<b>QA</b>")]
    public void Puesto_ConLoQueNoDebeEntrar_SeRechaza(string puesto) =>
        Rechazar(nameof(DatosEmpleado.Puesto), puesto: puesto);

    [Theory]
    [InlineData("1900-01-01", true)]
    [InlineData("1899-12-31", false)]
    [InlineData("0001-01-01", false)]
    [InlineData("2027-12-30", true)]
    [InlineData("2027-12-31", false)]
    [InlineData("9999-12-31", false)]
    public void Fecha_RespetaSusLimites(string fecha, bool seAcepta) =>
        Assert.Equal(seAcepta, SeAcepta(fecha: DateOnly.Parse(fecha, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Fecha_UnAnioDespuesDeUn29DeFebrero_EsEl28()
    {
        var bisiesto = new DateOnly(2028, 2, 29);

        Assert.True(DatosEmpleado.Validar(Nombre, Telefono, Puesto, new DateOnly(2029, 2, 28), bisiesto, out _, out _));
        Assert.False(DatosEmpleado.Validar(Nombre, Telefono, Puesto, new DateOnly(2029, 3, 1), bisiesto, out _, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n\u00A0")]
    public void TodoVacio_DaUnErrorPorCampo_EnOrdenYTodosJuntos(string? vacio)
    {
        var seAcepto = DatosEmpleado.Validar(vacio, vacio, vacio, null, _hoy, out var datos, out var errores);

        Assert.False(seAcepto);
        Assert.Null(datos);
        Assert.Equal(["Nombre", "Telefono", "Puesto", "FechaIngreso"], errores.Select(error => error.Campo));
        Assert.All(errores, error => Assert.EndsWith("obligatorio.", error.Mensaje.Replace("obligatoria", "obligatorio", StringComparison.Ordinal), StringComparison.Ordinal));
    }

    // Una fila por cada mensaje que existe. El dato de cada fila es personal y no debe volver en la respuesta.
    [Theory]
    [InlineData("9Zutano", "Zutano", "*Zutano", "empieza con una letra", "solo admite números", "letra o un número")]
    [InlineData("Zutano9", "987654321", "Zutano;", "solo admite letras", "México lleva 10", "solo admite letras")]
    [InlineData("Zutano--Paz", "+987654321", "Zutano--Paz", "guiones seguidos", "otro país lleva", "guiones seguidos")]
    [InlineData(LargoDeMas, "+52987654321", LargoDeMas, "hasta 120", "México lleva 10", "hasta 80")]
    public void LosMensajes_ExplicanElError_SinRepetirElDato(
        string nombre, string telefono, string puesto, string porNombre, string porTelefono, string porPuesto)
    {
        DatosEmpleado.Validar(nombre, telefono, puesto, new DateOnly(1812, 3, 4), _hoy, out _, out var errores);

        var mensajes = errores.Select(error => error.Mensaje).ToArray();
        Assert.Equal(4, mensajes.Length);
        Assert.Contains(porNombre, mensajes[0], StringComparison.Ordinal);
        Assert.Contains(porTelefono, mensajes[1], StringComparison.Ordinal);
        Assert.Contains(porPuesto, mensajes[2], StringComparison.Ordinal);
        Assert.Contains("de 1900 a un año", mensajes[3], StringComparison.Ordinal);
        Assert.All(mensajes, mensaje => Assert.All(
            _personales,
            dato => Assert.DoesNotContain(dato, mensaje, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void AlEscribirseEnUnRegistro_NoMuestraDatosPersonales()
    {
        var datos = Aceptar();
        var empleado = new Empleado(datos);

        Assert.Equal("RegistroEmpleados.Dominio.DatosEmpleado", datos.ToString());
        Assert.Equal("RegistroEmpleados.Dominio.Empleado", empleado.ToString());
    }

    private static bool SeAcepta(
        string? nombre = Nombre, string? telefono = Telefono, string? puesto = Puesto, DateOnly? fecha = null) =>
        DatosEmpleado.Validar(nombre, telefono, puesto, fecha ?? _ingreso, _hoy, out _, out _);

    private static DatosEmpleado Aceptar(
        string? nombre = Nombre, string? telefono = Telefono, string? puesto = Puesto, DateOnly? fecha = null)
    {
        DatosEmpleado.Validar(nombre, telefono, puesto, fecha ?? _ingreso, _hoy, out var datos, out var errores);

        Assert.Empty(errores);
        return Assert.IsType<DatosEmpleado>(datos);
    }

    // El campo equivocado debe ser el único señalado: los otros tres están bien.
    private static void Rechazar(
        string campo, string? nombre = Nombre, string? telefono = Telefono, string? puesto = Puesto)
    {
        Assert.False(DatosEmpleado.Validar(nombre, telefono, puesto, _ingreso, _hoy, out var datos, out var errores));

        Assert.Null(datos);
        Assert.Equal(campo, Assert.Single(errores).Campo);
    }
}
