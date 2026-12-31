using System.Globalization;
using RegistroEmpleados.Aplicacion;
using Xunit;

namespace RegistroEmpleados.Unitarias.Aplicacion;

public class ServicioEmpleadosPruebas
{
    private readonly RepositorioEnMemoria _repositorio = new();
    private readonly RelojFijo _reloj = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly ServicioEmpleados _servicio;

    public ServicioEmpleadosPruebas() => _servicio = new ServicioEmpleados(_repositorio, _reloj);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Listar_SinNadie_DaUnaListaVacia() => Assert.Empty(await _servicio.ListarAsync(Cancelacion));

    [Fact]
    public async Task Listar_DaATodosConTodosSusDatos()
    {
        _repositorio.Agregar(Ejemplos.Datos());
        _repositorio.Agregar(Ejemplos.Datos("Eva Paz", "+34910000102", "Gerente", new DateOnly(2025, 6, 1)));

        var lista = await _servicio.ListarAsync(Cancelacion);

        Assert.Equal([1, 2], lista.Select(empleado => empleado.Id));
        Assert.Equal(
            ("Eva Paz", "+34910000102", "Gerente", new DateOnly(2025, 6, 1)),
            (lista[1].Nombre, lista[1].Telefono, lista[1].Puesto, lista[1].FechaIngreso));
    }

    [Fact]
    public async Task Obtener_DaAlQueSePidio()
    {
        _repositorio.Agregar(Ejemplos.Datos());
        var id = _repositorio.Agregar(Ejemplos.Datos("Eva Paz"));

        var resultado = await _servicio.ObtenerAsync(id, Cancelacion);

        Assert.Equal(EstadoOperacion.Correcto, resultado.Estado);
        Assert.Equal("Eva Paz", resultado.Empleado?.Nombre);
    }

    [Fact]
    public async Task Crear_GuardaLosDatosLimpios_YDevuelveElId()
    {
        var resultado = await _servicio.CrearAsync(Solicitud("  Ana   López ", "(55) 1234-5678"), Cancelacion);

        Assert.Equal(EstadoOperacion.Correcto, resultado.Estado);
        Assert.Equal((1, "Ana López", "5512345678"), (resultado.Empleado!.Id, resultado.Empleado.Nombre, resultado.Empleado.Telefono));
        Assert.Equal("Ana López", Assert.Single(await _servicio.ListarAsync(Cancelacion)).Nombre);
    }

    [Fact]
    public async Task Crear_ConErrores_LosDiceTodos_YNoGuardaNada()
    {
        var resultado = await _servicio.CrearAsync(new SolicitudEmpleado(), Cancelacion);

        Assert.Equal(EstadoOperacion.DatosInvalidos, resultado.Estado);
        Assert.Null(resultado.Empleado);
        Assert.Equal(["FechaIngreso", "Nombre", "Puesto", "Telefono"], resultado.Errores.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("El nombre es obligatorio.", resultado.Errores["Nombre"]);
        Assert.Equal(0, _repositorio.Escrituras);
    }

    [Fact]
    public async Task Crear_AlguienQueYaEsta_LoDice_YNoLoDuplica()
    {
        await _servicio.CrearAsync(Solicitud(), Cancelacion);

        var resultado = await _servicio.CrearAsync(Solicitud("ana lópez", "55 1234 5678"), Cancelacion);

        Assert.Equal(EstadoOperacion.YaExiste, resultado.Estado);
        Assert.Equal(1, _repositorio.Escrituras);
    }

    [Theory]
    [InlineData("2027-12-30", EstadoOperacion.Correcto)]
    [InlineData("2027-12-31", EstadoOperacion.DatosInvalidos)]
    public async Task HoyEsElDiaDeAqui_NoElDeUtc(string fecha, EstadoOperacion esperado)
    {
        // En UTC ya es 31 de diciembre; en México todavía es 30.
        _reloj.Ahora = new DateTimeOffset(2026, 12, 31, 3, 0, 0, TimeSpan.Zero);
        _reloj.Zona = TimeZoneInfo.CreateCustomTimeZone("aqui", TimeSpan.FromHours(-6), "aqui", "aqui");

        var solicitud = Solicitud(fecha: DateOnly.Parse(fecha, CultureInfo.InvariantCulture));

        Assert.Equal(esperado, (await _servicio.CrearAsync(solicitud, Cancelacion)).Estado);
    }

    [Fact]
    public async Task Actualizar_CambiaLosDatos_YLaHuella()
    {
        var id = _repositorio.Agregar(Ejemplos.Datos());
        var antes = (await _servicio.ObtenerAsync(id, Cancelacion)).Empleado!;

        var resultado = await _servicio.ActualizarAsync(id, Solicitud("Eva Paz"), antes.Huella, Cancelacion);

        Assert.Equal(EstadoOperacion.Correcto, resultado.Estado);
        Assert.Equal((id, "Eva Paz"), (resultado.Empleado!.Id, resultado.Empleado.Nombre));
        Assert.NotEqual(antes.Huella, resultado.Empleado.Huella);
        Assert.Equal(resultado.Empleado.Huella, (await _servicio.ObtenerAsync(id, Cancelacion)).Empleado!.Huella);
    }

    [Fact]
    public async Task Actualizar_ConErrores_NoGuardaNada()
    {
        var id = _repositorio.Agregar(Ejemplos.Datos());

        var resultado = await _servicio.ActualizarAsync(id, Solicitud("Ana3"), null, Cancelacion);

        Assert.Equal(EstadoOperacion.DatosInvalidos, resultado.Estado);
        Assert.Equal("Nombre", Assert.Single(resultado.Errores).Key);
        Assert.Equal(0, _repositorio.Escrituras);
    }

    [Fact]
    public async Task Actualizar_ConLosDatosDeOtraPersona_DiceQueYaExiste()
    {
        _repositorio.Agregar(Ejemplos.Datos());
        var id = _repositorio.Agregar(Ejemplos.Datos("Eva Paz"));

        Assert.Equal(EstadoOperacion.YaExiste, (await _servicio.ActualizarAsync(id, Solicitud(), null, Cancelacion)).Estado);
        Assert.Equal("Eva Paz", (await _servicio.ObtenerAsync(id, Cancelacion)).Empleado!.Nombre);
    }

    [Fact]
    public async Task QuienNoExiste_SeDice_EnLasTresOperaciones()
    {
        Assert.Equal(EstadoOperacion.NoExiste, (await _servicio.ObtenerAsync(99, Cancelacion)).Estado);
        Assert.Equal(EstadoOperacion.NoExiste, (await _servicio.ActualizarAsync(99, Solicitud(), "x", Cancelacion)).Estado);
        Assert.Equal(EstadoOperacion.NoExiste, (await _servicio.EliminarAsync(99, "x", Cancelacion)).Estado);
    }

    [Fact]
    public async Task Eliminar_LoQuita_YLaSegundaVezYaNoExiste()
    {
        var id = _repositorio.Agregar(Ejemplos.Datos());
        var huella = (await _servicio.ObtenerAsync(id, Cancelacion)).Empleado!.Huella;

        Assert.Equal(EstadoOperacion.Correcto, (await _servicio.EliminarAsync(id, huella, Cancelacion)).Estado);
        Assert.Equal(EstadoOperacion.NoExiste, (await _servicio.EliminarAsync(id, huella, Cancelacion)).Estado);
        Assert.Empty(await _servicio.ListarAsync(Cancelacion));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SiAlguienLoCambioAntes_NoSePisa_YSeMuestraComoQuedo(bool eliminar)
    {
        var id = _repositorio.Agregar(Ejemplos.Datos());
        var huellaVieja = (await _servicio.ObtenerAsync(id, Cancelacion)).Empleado!.Huella;
        _repositorio.Cambiar(id, Ejemplos.Datos(puesto: "Gerente"));

        var resultado = await Intentar(eliminar, id, huellaVieja);

        Assert.Equal(EstadoOperacion.CambioAntes, resultado.Estado);
        Assert.Equal("Gerente", resultado.Empleado!.Puesto);
        Assert.Equal(0, _repositorio.Escrituras);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task SiAlguienSeAdelantaJustoAlGuardar_TampocoSePisa(bool eliminar, bool conHuella)
    {
        var id = _repositorio.Agregar(Ejemplos.Datos());
        var huella = conHuella ? (await _servicio.ObtenerAsync(id, Cancelacion)).Empleado!.Huella : null;
        _repositorio.AntesDeGuardar = () => _repositorio.Cambiar(id, Ejemplos.Datos(puesto: "Gerente"));

        var resultado = await Intentar(eliminar, id, huella);

        Assert.Equal(EstadoOperacion.CambioAntes, resultado.Estado);
        Assert.Equal("Gerente", resultado.Empleado!.Puesto);
        Assert.Equal(0, _repositorio.Escrituras);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SiAlguienLoEliminaJustoAlGuardar_SeDiceQueYaNoExiste(bool eliminar)
    {
        var id = _repositorio.Agregar(Ejemplos.Datos());
        _repositorio.AntesDeGuardar = () => _repositorio.Quitar(id);

        Assert.Equal(EstadoOperacion.NoExiste, (await Intentar(eliminar, id, null)).Estado);
    }

    [Fact]
    public async Task SinHuella_SeGuardaSinPreguntar()
    {
        var id = _repositorio.Agregar(Ejemplos.Datos());

        Assert.Equal(EstadoOperacion.Correcto, (await _servicio.ActualizarAsync(id, Solicitud("Eva Paz"), null, Cancelacion)).Estado);
    }

    [Fact]
    public async Task SiQuienLoPidioYaNoEspera_NoSeGuarda()
    {
        using var yaNo = new CancellationTokenSource();
        await yaNo.CancelAsync();
        var id = _repositorio.Agregar(Ejemplos.Datos());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _servicio.CrearAsync(Solicitud("Eva Paz"), yaNo.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _servicio.ActualizarAsync(id, Solicitud("Eva Paz"), null, yaNo.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _servicio.EliminarAsync(id, null, yaNo.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _servicio.ListarAsync(yaNo.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _servicio.ObtenerAsync(id, yaNo.Token));
        Assert.Equal(0, _repositorio.Escrituras);
    }

    [Fact]
    public async Task LaHuella_CambiaConCadaDato()
    {
        int[] ids =
        [
            _repositorio.Agregar(Ejemplos.Datos()),
            _repositorio.Agregar(Ejemplos.Datos()),
        ];
        var huellas = new List<string> { await HuellaDe(ids[0]), await HuellaDe(ids[1]) };

        foreach (var datos in new[]
        {
            Ejemplos.Datos(nombre: "Ana Lopez"),
            Ejemplos.Datos(nombre: "ana lópez"),
            Ejemplos.Datos(telefono: "5512345679"),
            Ejemplos.Datos(puesto: "Analista 2"),
            Ejemplos.Datos(fecha: new DateOnly(2024, 1, 16)),
        })
        {
            _repositorio.Cambiar(ids[0], datos);
            huellas.Add(await HuellaDe(ids[0]));
        }

        Assert.Equal(huellas.Count, huellas.Distinct(StringComparer.Ordinal).Count());
        Assert.All(huellas, huella => Assert.Matches("^[A-Za-z0-9_-]{22}$", huella));
    }

    // Fija el valor: si el cálculo cambiara, o dependiera del idioma del equipo, dos servidores no estarían de acuerdo.
    [Theory]
    [InlineData("es-MX")]
    [InlineData("ar-SA")]
    [InlineData("th-TH")]
    public async Task LaHuella_EsLaMismaEnCualquierEquipo(string idioma)
    {
        var anterior = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(idioma);

            Assert.Equal("ReDSlzNugs3oE8QN9Wzj7A", await HuellaDe(_repositorio.Agregar(Ejemplos.Datos())));
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }

    [Fact]
    public async Task AlEscribirseEnUnRegistro_NoMuestranDatosPersonales()
    {
        var solicitud = Solicitud();
        var resultado = await _servicio.CrearAsync(solicitud, Cancelacion);

        Assert.All(
            new object[] { solicitud, resultado, resultado.Empleado! },
            objeto => Assert.Equal(objeto.GetType().FullName, objeto.ToString()));
    }

    private async Task<string> HuellaDe(int id) => (await _servicio.ObtenerAsync(id, Cancelacion)).Empleado!.Huella;

    private Task<Resultado> Intentar(bool eliminar, int id, string? huella) => eliminar
        ? _servicio.EliminarAsync(id, huella, Cancelacion)
        : _servicio.ActualizarAsync(id, Solicitud("Eva Paz"), huella, Cancelacion);

    private static SolicitudEmpleado Solicitud(
        string nombre = "Ana López", string telefono = "5512345678", DateOnly? fecha = null) =>
        new() { Nombre = nombre, Telefono = telefono, Puesto = "Analista", FechaIngreso = fecha ?? new DateOnly(2024, 1, 15) };

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public DateTimeOffset Ahora { get; set; } = ahora;

        public TimeZoneInfo Zona { get; set; } = TimeZoneInfo.Utc;

        public override TimeZoneInfo LocalTimeZone => Zona;

        public override DateTimeOffset GetUtcNow() => Ahora;
    }
}
