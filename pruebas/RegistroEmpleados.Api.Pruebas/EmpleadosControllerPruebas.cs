using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using RegistroEmpleados.Unitarias;
using RegistroEmpleados.Unitarias.Aplicacion;
using Xunit;

namespace RegistroEmpleados.Api.Pruebas;

public sealed class EmpleadosControllerPruebas : IAsyncDisposable
{
    private const string Todos = "/api/empleados";
    private const string Ana = """{"nombre":"Ana López","telefono":"55 1234 5678","puesto":"Analista","fechaIngreso":"2024-01-15"}""";
    private const string Eva = """{"nombre":"Eva Paz","telefono":"+34910000102","puesto":"Gerente","fechaIngreso":"2025-06-01"}""";

    private readonly RepositorioEnMemoria _almacen = new();
    private readonly ApiDePrueba _api;
    private readonly HttpClient _cliente;

    public EmpleadosControllerPruebas()
    {
        _api = new ApiDePrueba(almacen: _almacen);
        _cliente = _api.CreateClient();
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        return _api.DisposeAsync();
    }

    [Fact]
    public async Task Listar_SinNadie_DaUnaListaVacia()
    {
        var respuesta = await Pedir("GET", Todos);

        Assert.Equal((HttpStatusCode.OK, "[]"), (respuesta.Estado, respuesta.Texto));
    }

    [Fact]
    public async Task Listar_DaATodos_ConSusDatosYNadaMas()
    {
        _almacen.Agregar(Ejemplos.Datos("José Ñáñez"));
        _almacen.Agregar(Ejemplos.Datos("Eva Paz"));

        var respuesta = await Pedir("GET", Todos);

        Assert.Equal(HttpStatusCode.OK, respuesta.Estado);
        Assert.Equal(2, respuesta.Json.GetArrayLength());
        Assert.Equal(
            ["id", "nombre", "telefono", "puesto", "fechaIngreso", "huella"],
            respuesta.Json[0].EnumerateObject().Select(campo => campo.Name));
        Assert.Contains(
            "\"id\":1,\"nombre\":\"José Ñáñez\",\"telefono\":\"5512345678\",\"puesto\":\"Analista\",\"fechaIngreso\":\"2024-01-15\"",
            respuesta.Texto,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Obtener_DaAlQueSePidio_YSuHuella()
    {
        _almacen.Agregar(Ejemplos.Datos());
        _almacen.Agregar(Ejemplos.Datos("Eva Paz"));

        var respuesta = await Pedir("GET", $"{Todos}/2");

        Assert.Equal((HttpStatusCode.OK, "Eva Paz"), (respuesta.Estado, respuesta.Dato("nombre")));
        Assert.Equal($"\"{respuesta.Dato("huella")}\"", respuesta.Huella);
    }

    [Theory]
    [InlineData("GET", "999")]
    [InlineData("PUT", "999")]
    [InlineData("DELETE", "999")]
    [InlineData("GET", "0")]
    [InlineData("GET", "-1")]
    [InlineData("GET", "abc")]
    [InlineData("GET", "1;DROP TABLE Empleados")]
    [InlineData("DELETE", "99999999999999999999")]
    public async Task QuienNoExiste_Es404(string metodo, string id)
    {
        _almacen.Agregar(Ejemplos.Datos());

        var respuesta = await Pedir(metodo, $"{Todos}/{id}", metodo == "PUT" ? Eva : null);

        respuesta.EsProblema(HttpStatusCode.NotFound, "No encontrado");
        Assert.Equal(0, _almacen.Escrituras);
    }

    [Fact]
    public async Task Crear_Da201_YLaDireccionDondeQuedo()
    {
        var creado = await Pedir("POST", Todos, Ana);

        Assert.Equal(HttpStatusCode.Created, creado.Estado);
        Assert.Equal($"{Todos}/1", creado.Direccion);
        Assert.Equal((1, "5512345678"), (creado.Json.GetProperty("id").GetInt32(), creado.Dato("telefono")));

        var leido = await Pedir("GET", creado.Direccion!);
        Assert.Equal((creado.Texto, creado.Huella), (leido.Texto, leido.Huella));
    }

    [Fact]
    public async Task Crear_ConDatosPorCorregir_DiceQueTieneCadaCampo()
    {
        var respuesta = await Pedir("POST", Todos, """{"nombre":"Ana <b>","telefono":"123","puesto":" ","fechaIngreso":"1800-01-01"}""");

        respuesta.EsProblema(HttpStatusCode.BadRequest, "Solicitud no válida");
        var errores = respuesta.Json.GetProperty("errors");
        Assert.Equal(["nombre", "telefono", "puesto", "fechaIngreso"], errores.EnumerateObject().Select(campo => campo.Name));
        Assert.Equal("El puesto es obligatorio.", errores.GetProperty("puesto")[0].GetString());
        Assert.Equal(0, _almacen.Escrituras);
    }

    [Fact]
    public async Task Crear_SinNada_PideLosCuatroDatos()
    {
        var respuesta = await Pedir("POST", Todos, "{}");

        respuesta.EsProblema(HttpStatusCode.BadRequest, "Solicitud no válida");
        Assert.All(
            respuesta.Json.GetProperty("errors").EnumerateObject(),
            campo => Assert.Contains("obligatori", campo.Value[0].GetString(), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("nombre", "5")]
    [InlineData("telefono", "5512345678")]
    [InlineData("puesto", "[\"Analista\"]")]
    [InlineData("puesto", "{\"a\":1}")]
    [InlineData("nombre", "\"\\ud800\"")]
    [InlineData("fechaIngreso", "\"31/12/2024\"")]
    [InlineData("fechaIngreso", "\"2024-02-30\"")]
    [InlineData("fechaIngreso", "\"\"")]
    [InlineData("fechaIngreso", "20240115")]
    public async Task UnDatoDeOtroTipo_SeSenalaPorSuNombre(string campo, string valor)
    {
        var respuesta = await Pedir("POST", Todos, $"{{\"{campo}\":{valor}}}");

        respuesta.EsProblema(HttpStatusCode.BadRequest, "Solicitud no válida");
        var error = Assert.Single(respuesta.Json.GetProperty("errors").EnumerateObject());
        Assert.Equal(campo, error.Name);
        Assert.Contains(
            campo == "fechaIngreso" ? "como AAAA-MM-DD" : "como texto", error.Value[0].GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ElMismoDatoDosVeces_SeRechaza()
    {
        var respuesta = await Pedir("POST", Todos, """{"nombre":"Ana","nombre":"Eva"}""");

        respuesta.EsProblema(HttpStatusCode.BadRequest, "Solicitud no válida");
        Assert.Contains(
            "una sola vez", respuesta.Json.GetProperty("errors").GetProperty("nombre")[0].GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("5")]
    [InlineData("{")]
    [InlineData("{} basura")]
    [InlineData("nombre=Ana")]
    public async Task LoQueNoSePuedeLeer_DiceQueEnviar(string cuerpo)
    {
        var respuesta = await Pedir("POST", Todos, cuerpo);

        respuesta.EsProblema(HttpStatusCode.BadRequest, "Solicitud no válida");
        Assert.Equal("Envíe un objeto JSON con nombre, telefono, puesto, fechaIngreso.", respuesta.Dato("detail"));
        Assert.False(respuesta.Json.TryGetProperty("errors", out _));
    }

    // Un formulario de otro sitio solo puede enviar estos tipos. Al rechazarlos, no puede crear a nadie.
    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("multipart/form-data")]
    public async Task SoloSeAceptaJson(string tipo)
    {
        var respuesta = await Pedir("POST", Todos, Ana, tipo: tipo);

        respuesta.EsProblema(HttpStatusCode.UnsupportedMediaType, "Formato no admitido");
        Assert.Equal(0, _almacen.Escrituras);
    }

    [Fact]
    public async Task LaMismaPersona_NoEntraDosVeces()
    {
        await Pedir("POST", Todos, Ana);
        await Pedir("POST", Todos, Eva);

        (await Pedir("POST", Todos, Ana)).EsProblema(HttpStatusCode.Conflict, "Ya existe");
        (await Pedir("PUT", $"{Todos}/2", Ana)).EsProblema(HttpStatusCode.Conflict, "Ya existe");
    }

    [Fact]
    public async Task Actualizar_GuardaYDaLaHuellaNueva_SinMirarElIdDelCuerpo()
    {
        var antes = await Pedir("POST", Todos, Ana);
        await Pedir("POST", Todos, """{"nombre":"Leo Paz","telefono":"5512345678","puesto":"QA","fechaIngreso":"2024-01-15"}""");

        var despues = await Pedir("PUT", $"{Todos}/1", Eva.Replace("{", "{\"id\":2,", StringComparison.Ordinal), antes.Huella);

        Assert.Equal((HttpStatusCode.OK, "Eva Paz"), (despues.Estado, despues.Dato("nombre")));
        Assert.NotEqual(antes.Huella, despues.Huella);
        Assert.Equal(despues.Texto, (await Pedir("GET", $"{Todos}/1")).Texto);
        Assert.Equal("Leo Paz", (await Pedir("GET", $"{Todos}/2")).Dato("nombre"));
    }

    [Fact]
    public async Task Actualizar_ConDatosPorCorregir_NoGuarda()
    {
        await Pedir("POST", Todos, Ana);

        (await Pedir("PUT", $"{Todos}/1", "{}")).EsProblema(HttpStatusCode.BadRequest, "Solicitud no válida");
        Assert.Equal(1, _almacen.Escrituras);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task SiAlguienLoCambioAntes_Es412_YDiceComoQuedo(string metodo)
    {
        var visto = await Pedir("POST", Todos, Ana);
        var actual = await Pedir("PUT", $"{Todos}/1", Eva);

        var tarde = await Pedir(metodo, $"{Todos}/1", metodo == "PUT" ? Ana : null, visto.Huella);

        tarde.EsProblema(HttpStatusCode.PreconditionFailed, "Alguien lo cambió antes");
        Assert.Equal(actual.Texto, tarde.Json.GetProperty("empleado").GetRawText());
        Assert.Equal(actual.Huella, tarde.Huella);
        Assert.Equal("Eva Paz", (await Pedir("GET", $"{Todos}/1")).Dato("nombre"));
    }

    // Una huella que no se entiende nunca equivale a no haberla mandado: sería guardar sin revisar.
    [Theory]
    [InlineData(null, true)]
    [InlineData("*", true)]
    [InlineData("HUELLA", true)]
    [InlineData("\"HUELLA\"", true)]
    [InlineData("W/\"HUELLA\"", false)]
    [InlineData("\"otra\", \"HUELLA\"", false)]
    [InlineData("\"\"", false)]
    [InlineData("basura", false)]
    public async Task LaHuella_SeRevisaSiempreQueSeMande(string? forma, bool guarda)
    {
        var visto = await Pedir("POST", Todos, Ana);

        var huella = forma?.Replace("HUELLA", visto.Dato("huella"), StringComparison.Ordinal);
        var respuesta = await Pedir("PUT", $"{Todos}/1", Eva, huella);

        Assert.Equal(guarda ? HttpStatusCode.OK : HttpStatusCode.PreconditionFailed, respuesta.Estado);
    }

    [Fact]
    public async Task Eliminar_Da204SinContenido_YLaSegundaVez404()
    {
        var visto = await Pedir("POST", Todos, Ana);

        var borrado = await Pedir("DELETE", $"{Todos}/1", huella: visto.Huella);

        Assert.Equal((HttpStatusCode.NoContent, ""), (borrado.Estado, borrado.Texto));
        (await Pedir("DELETE", $"{Todos}/1")).EsProblema(HttpStatusCode.NotFound, "No encontrado");
    }

    [Theory]
    [InlineData("PATCH", "/api/empleados/1")]
    [InlineData("DELETE", "/api/empleados")]
    [InlineData("PUT", "/api/empleados")]
    public async Task LoQueNoSePuedeHacer_Es405(string metodo, string direccion) =>
        (await Pedir(metodo, direccion)).EsProblema(HttpStatusCode.MethodNotAllowed, "Operación no permitida");

    [Fact]
    public async Task SinCadenaDeConexion_NoArranca_YDiceDondeEscribirla()
    {
        await using var api = new ApiDePrueba(cadena: "");

        var falla = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("ConnectionStrings__RegistroEmpleados", falla.Message, StringComparison.Ordinal);
    }

    private async Task<Respuesta> Pedir(
        string metodo, string direccion, string? cuerpo = null, string? huella = null, string tipo = "application/json")
    {
        using var peticion = new HttpRequestMessage(new HttpMethod(metodo), new Uri(direccion, UriKind.Relative));

        if (cuerpo is not null)
        {
            peticion.Content = new StringContent(cuerpo, Encoding.UTF8, new MediaTypeHeaderValue(tipo));
        }

        if (huella is not null)
        {
            peticion.Headers.TryAddWithoutValidation("If-Match", huella);
        }

        using var respuesta = await _cliente.SendAsync(peticion, Cancelacion);

        return new Respuesta(
            respuesta.StatusCode,
            await respuesta.Content.ReadAsStringAsync(Cancelacion),
            respuesta.Content.Headers.ContentType?.MediaType,
            respuesta.Headers.ETag?.ToString(),
            respuesta.Headers.Location?.ToString());
    }

    private sealed record Respuesta(HttpStatusCode Estado, string Texto, string? Tipo, string? Huella, string? Direccion)
    {
        public JsonElement Json => JsonSerializer.Deserialize<JsonElement>(Texto);

        public string? Dato(string nombre) => Json.GetProperty(nombre).GetString();

        public void EsProblema(HttpStatusCode estado, string titulo)
        {
            Assert.Equal((estado, "application/problem+json"), (Estado, Tipo));
            Assert.Equal((titulo, (int)estado), (Dato("title"), Json.GetProperty("status").GetInt32()));
            Assert.NotEmpty(Dato("traceId")!);
            Assert.False(Json.TryGetProperty("type", out _));
            Assert.DoesNotMatch("(?i)json value|could not|exception|system\\.|the field|required", Texto);
        }
    }
}
