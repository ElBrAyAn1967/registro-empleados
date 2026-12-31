using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using RegistroEmpleados.Aplicacion;
using Xunit;

namespace RegistroEmpleados.Api.Pruebas;

public sealed class ErroresPruebas
{
    private const string DatoPersonal = "Zutano Secreto, 5598765432";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(400, "Solicitud no válida")]
    [InlineData(404, "No encontrado")]
    [InlineData(405, "Operación no permitida")]
    [InlineData(408, "Se agotó el tiempo")]
    [InlineData(409, "Ya existe")]
    [InlineData(412, "Alguien lo cambió antes")]
    [InlineData(413, "Demasiado grande")]
    [InlineData(415, "Formato no admitido")]
    [InlineData(418, "Solicitud no válida")]
    [InlineData(429, "Demasiadas solicitudes")]
    [InlineData(500, "Error inesperado")]
    [InlineData(502, "Error inesperado")]
    [InlineData(503, "Servicio no disponible")]
    [InlineData(504, "Se agotó el tiempo")]
    public async Task CadaError_TieneElMismoFormato_YEnEspanol(int estado, string titulo)
    {
        await using var api = new ApiDePrueba(http =>
        {
            http.Response.StatusCode = estado;
            return Task.CompletedTask;
        });

        var (texto, problema) = await PedirAsync(api, (HttpStatusCode)estado);

        Assert.Equal(["title", "status", "detail", "traceId"], problema.EnumerateObject().Select(campo => campo.Name));
        Assert.Equal(titulo, problema.GetProperty("title").GetString());
        Assert.Contains($"\"{titulo}\"", texto, StringComparison.Ordinal);
        Assert.EndsWith(".", problema.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    // Así responden los controladores.
    [Fact]
    public async Task UnErrorEscritoPorNet_TieneElMismoFormato_YConservaSuDetalle()
    {
        await using var api = new ApiDePrueba(http => Results.Problem("Un detalle propio.", statusCode: 409).ExecuteAsync(http));

        var (texto, problema) = await PedirAsync(api, HttpStatusCode.Conflict);

        Assert.Equal(["title", "status", "detail", "traceId"], problema.EnumerateObject().Select(campo => campo.Name));
        Assert.Contains("\"Ya existe\"", texto, StringComparison.Ordinal);
        Assert.Contains("\"Un detalle propio.\"", texto, StringComparison.Ordinal);
    }

    // En Development, .NET mostraría una página con la pila completa.
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task LoInesperado_NoDaDetalles_YSeEncuentraPorSuRastreo(string entorno)
    {
        await using var api = new ApiDePrueba(
            _ => throw new InvalidOperationException(DatoPersonal, new FormatException(DatoPersonal)), entorno: entorno);

        var (texto, problema) = await PedirAsync(api, HttpStatusCode.InternalServerError);

        Assert.DoesNotMatch("(?i)exception|zutano|5598765432|   at |\\.cs", texto);
        var falla = Assert.Single(api.Registro, linea => linea.Nivel >= LogLevel.Error).Texto;
        Assert.Contains(problema.GetProperty("traceId").GetString()!, falla, StringComparison.Ordinal);
        Assert.Contains("System.InvalidOperationException", falla, StringComparison.Ordinal);
        Assert.Contains("System.FormatException", falla, StringComparison.Ordinal);
        Assert.Contains(nameof(LoInesperado_NoDaDetalles_YSeEncuentraPorSuRastreo), falla, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Registro, linea => linea.Texto.Contains("Zutano", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task ConLaBaseApagada_Es503_SinUnaPalabraDeSql(string entorno)
    {
        await using var api = new ApiDePrueba(entorno: entorno);

        var (texto, problema) = await PedirAsync(api, HttpStatusCode.ServiceUnavailable, direccion: "/api/empleados");

        Assert.DoesNotMatch("(?i)sql|server|microsoft|127\\.0|interna|quien|exception|conexi|base de datos", texto);
        Assert.Contains(api.Registro, linea => linea.Nivel == LogLevel.Error
            && linea.Texto.Contains(problema.GetProperty("traceId").GetString()!, StringComparison.Ordinal)
            && linea.Texto.Contains("EmpleadosController.Listar", StringComparison.Ordinal)
            && linea.Texto.Contains("No se pudo abrir la conexión", StringComparison.Ordinal));
        Assert.DoesNotContain(api.Registro, linea => linea.Texto.Contains(ApiDePrueba.Clave, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true, HttpStatusCode.ServiceUnavailable)]
    [InlineData(false, HttpStatusCode.InternalServerError)]
    public async Task UnaFallaDeLaBase_Es503SoloSiEsPasajera(bool noDisponible, HttpStatusCode estado)
    {
        await using var api = new ApiDePrueba(_ => throw new FallaDeBaseException("SQL Server: error 547.", noDisponible));

        var (texto, _) = await PedirAsync(api, estado);

        Assert.DoesNotContain("547", texto, StringComparison.Ordinal);
        Assert.Contains(api.Registro, linea => linea.Texto.Contains("error 547", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UnErrorDeQuienLlama_ConservaSuCodigo_YNoSeRegistraComoFalla()
    {
        await using var api = new ApiDePrueba(_ => throw new BadHttpRequestException(DatoPersonal, 413));

        var (texto, _) = await PedirAsync(api, HttpStatusCode.RequestEntityTooLarge);

        Assert.DoesNotContain("Zutano", texto, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Registro, linea => linea.Nivel >= LogLevel.Error);
        Assert.DoesNotContain(api.Registro, linea => linea.Texto.Contains("Zutano", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("text/html")]
    [InlineData("application/xml")]
    [InlineData("image/png")]
    public async Task ElFormato_NoDependeDeLoQueSePida(string acepta)
    {
        await using var api = new ApiDePrueba(_ => throw new InvalidOperationException(DatoPersonal));

        await PedirAsync(api, HttpStatusCode.InternalServerError, acepta);

        Assert.DoesNotContain(api.Registro, linea => linea.Texto.Contains("Zutano", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CadaPeticion_TieneSuPropioRastreo_YNadieLoEligeDesdeFuera()
    {
        const string Ajeno = "11112222333344445555666677778888";
        await using var api = new ApiDePrueba(_ => throw new InvalidOperationException());
        using var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Add("traceparent", $"00-{Ajeno}-1111222233334444-01");
        cliente.DefaultRequestHeaders.Add("Request-Id", Ajeno);

        var rastreos = new HashSet<string>();
        for (var vez = 0; vez < 5; vez++)
        {
            using var respuesta = await cliente.GetAsync(new Uri("/", UriKind.Relative), Cancelacion);
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
            rastreos.Add(problema.GetProperty("traceId").GetString()!);
        }

        Assert.Equal(5, rastreos.Count);
        Assert.DoesNotContain(rastreos, rastreo => rastreo.Contains(Ajeno, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SiQuienLlamoYaSeFue_NoEsUnaFalla()
    {
        var llego = new TaskCompletionSource();
        var termino = new TaskCompletionSource();
        await using var api = new ApiDePrueba(async http =>
        {
            http.Response.OnCompleted(() =>
            {
                termino.SetResult();
                return Task.CompletedTask;
            });
            llego.SetResult();
            await Task.Delay(Timeout.Infinite, http.RequestAborted);
        });
        using var cliente = api.CreateClient();
        using var seFue = new CancellationTokenSource();

        var peticion = cliente.GetAsync(new Uri("/", UriKind.Relative), seFue.Token);
        await llego.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancelacion);
        await seFue.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => peticion);
        await termino.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancelacion);

        Assert.DoesNotContain(api.Registro, linea => linea.Nivel >= LogLevel.Error);
    }

    private static async Task<(string Texto, JsonElement Problema)> PedirAsync(
        ApiDePrueba api, HttpStatusCode esperado, string acepta = "application/json", string direccion = "/")
    {
        using var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(acepta));

        using var respuesta = await cliente.GetAsync(new Uri(direccion, UriKind.Relative), Cancelacion);
        var texto = await respuesta.Content.ReadAsStringAsync(Cancelacion);

        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        var problema = JsonSerializer.Deserialize<JsonElement>(texto);
        Assert.Equal((int)esperado, problema.GetProperty("status").GetInt32());
        Assert.NotEmpty(problema.GetProperty("traceId").GetString()!);

        return (texto, problema);
    }
}
