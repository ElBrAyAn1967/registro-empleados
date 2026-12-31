using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using RegistroEmpleados.Unitarias;
using RegistroEmpleados.Unitarias.Aplicacion;
using Xunit;

namespace RegistroEmpleados.Api.Pruebas;

public sealed class ProteccionPruebas
{
    private const string Todos = "/api/empleados";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", Todos, 200)]
    [InlineData("GET", "/salud/viva", 200)]
    [InlineData("GET", "/api/empleados/999", 404)]
    [InlineData("GET", "/no-existe", 500)]
    [InlineData("PATCH", Todos, 405)]
    [InlineData("DELETE", "/api/empleados/1", 204)]
    public async Task CadaRespuesta_LlevaSusEncabezados(string metodo, string direccion, int estado)
    {
        await using var api = ConUnaPersona(_ => throw new InvalidOperationException());
        using var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Add("Origin", "https://otro-sitio.example");
        using var peticion = new HttpRequestMessage(new HttpMethod(metodo), new Uri(direccion, UriKind.Relative));

        using var respuesta = await cliente.SendAsync(peticion, Cancelacion);

        Assert.Equal(estado, (int)respuesta.StatusCode);
        Assert.Equal("no-store", Encabezado("Cache-Control"));
        Assert.Equal("nosniff", Encabezado("X-Content-Type-Options"));
        Assert.Equal(
            "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; "
            + "base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
            Encabezado("Content-Security-Policy"));
        Assert.Equal("same-origin", Encabezado("Cross-Origin-Resource-Policy"));
        Assert.Equal("no-referrer", Encabezado("Referrer-Policy"));

        // Sin este permiso, el navegador no deja que otro sitio lea la respuesta.
        Assert.False(respuesta.Headers.Contains("Access-Control-Allow-Origin"));

        string Encabezado(string nombre) => Assert.Single(respuesta.Headers.GetValues(nombre));
    }

    // Un sitio ajeno puede hacer que su nombre apunte a este equipo. El navegador manda ese nombre, y aquí no se acepta.
    [Theory]
    [InlineData("localhost", HttpStatusCode.OK)]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("otro-sitio.example", HttpStatusCode.BadRequest)]
    public async Task SoloAtiendeASuPropioNombre(string nombre, HttpStatusCode estado)
    {
        await using var api = ConUnaPersona();
        using var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Host = nombre;

        using var respuesta = await cliente.GetAsync(new Uri(Todos, UriKind.Relative), Cancelacion);

        Assert.Equal(estado, respuesta.StatusCode);
    }

    [Fact]
    public async Task PasarseDePeticiones_Es429_DiceCuandoVolver_YNoAfectaAOtroEquipo()
    {
        await using var api = ConUnaPersona();
        using var cliente = api.CreateClient();

        for (var vez = 1; vez <= 300; vez++)
        {
            using var permitida = await Desde("10.0.0.1", vez);
            Assert.Equal(HttpStatusCode.OK, permitida.StatusCode);
        }

        using var demas = await Desde("10.0.0.1", 301);
        using var otroEquipo = await Desde("10.0.0.2", 1);

        Assert.Equal(HttpStatusCode.TooManyRequests, demas.StatusCode);
        Assert.InRange(demas.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        Assert.Contains("\"Demasiadas solicitudes\"", await demas.Content.ReadAsStringAsync(Cancelacion), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, otroEquipo.StatusCode);

        async Task<HttpResponseMessage> Desde(string equipo, int vez)
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Get, new Uri(Todos, UriKind.Relative));
            peticion.Headers.Add(ApiDePrueba.Equipo, equipo);

            // Decir que se viene de otro lado no da más oportunidades.
            peticion.Headers.Add("X-Forwarded-For", $"192.0.2.{vez % 250}");
            return await cliente.SendAsync(peticion, Cancelacion);
        }
    }

    [Fact]
    public async Task UnaPeticionQueNoTermina_SeCortaALosDiezSegundos()
    {
        await using var api = new ApiDePrueba(http => Task.Delay(Timeout.Infinite, http.RequestAborted));
        using var cliente = api.CreateClient();
        var reloj = Stopwatch.StartNew();

        using var respuesta = await cliente.GetAsync(new Uri("/", UriKind.Relative), Cancelacion);

        Assert.Equal(HttpStatusCode.GatewayTimeout, respuesta.StatusCode);
        Assert.InRange(reloj.Elapsed, TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(14));
        Assert.Contains("\"Se agotó el tiempo\"", await respuesta.Content.ReadAsStringAsync(Cancelacion), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(16 * 1024, false, HttpStatusCode.BadRequest)]
    [InlineData((16 * 1024) + 1, false, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData((16 * 1024) + 1, true, HttpStatusCode.RequestEntityTooLarge)]
    public async Task UnEnvioDeMasDe16Kb_SeRechaza_AunqueNoDigaSuTamano(int bytes, bool enPartes, HttpStatusCode estado)
    {
        await using var api = ConUnaPersona();
        api.UseKestrel(0);
        using var cliente = api.CreateClient();
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri(Todos, UriKind.Relative));
        peticion.Content = new StringContent($"{{\"nombre\":\"{new string('a', bytes - 13)}\"}}", Encoding.UTF8, "application/json");
        peticion.Headers.TransferEncodingChunked = enPartes;

        using var respuesta = await cliente.SendAsync(peticion, Cancelacion);

        Assert.Equal(estado, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.False(respuesta.Headers.Contains("Server"));
    }

    // Quien promete datos y no los manda ocuparía una conexión para siempre.
    [Fact]
    public async Task QuienNoTerminaDeEnviar_NoSeEsperaParaSiempre()
    {
        await using var api = ConUnaPersona();
        api.UseKestrel(0);
        using var cliente = api.CreateClient();
        using var conexion = new TcpClient();
        await conexion.ConnectAsync(IPAddress.Loopback, cliente.BaseAddress!.Port, Cancelacion);
        await using var canal = conexion.GetStream();
        var reloj = Stopwatch.StartNew();

        await canal.WriteAsync(
            Encoding.ASCII.GetBytes($"POST {Todos} HTTP/1.1\r\nHost: localhost\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{{"),
            Cancelacion);
        using var lector = new StreamReader(canal);
        var respuesta = await lector.ReadToEndAsync(Cancelacion);

        Assert.StartsWith("HTTP/1.1 408", respuesta, StringComparison.Ordinal);
        Assert.InRange(reloj.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(14));
    }

    [Fact]
    public async Task ConLaBaseApagada_EstaViva_PeroNoLista()
    {
        await using var api = new ApiDePrueba();
        using var cliente = api.CreateClient();

        using var viva = await cliente.GetAsync(new Uri("/salud/viva", UriKind.Relative), Cancelacion);
        using var lista = await cliente.GetAsync(new Uri("/salud/lista", UriKind.Relative), Cancelacion);
        var texto = await lista.Content.ReadAsStringAsync(Cancelacion);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable), (viva.StatusCode, lista.StatusCode));
        Assert.Equal("""{"estado":"bien"}""", await viva.Content.ReadAsStringAsync(Cancelacion));
        Assert.Contains("\"Servicio no disponible\"", texto, StringComparison.Ordinal);
        Assert.DoesNotMatch("(?i)sql|127\\.0|interna|quien|conexi", texto);
        Assert.DoesNotContain(api.Registro, linea => linea.Texto.Contains(ApiDePrueba.Clave, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CadaPeticion_DejaUnaLinea_SinDatosDeNadie()
    {
        await using var api = ConUnaPersona(_ => throw new InvalidOperationException("Zutano Secreto"));
        using var cliente = api.CreateClient();
        const string Zutano = """{"nombre":"Zutano Secreto","telefono":"5598765432","puesto":"Reservado","fechaIngreso":"2024-01-15"}""";

        await Pedir("GET", $"{Todos}?nombre=Zutano%20Secreto&telefono=5598765432");
        await Pedir("GET", "/buscar/Zutano%20Secreto%0Ainfo:%20falso");
        await Pedir("POST", Todos, Zutano);
        await Pedir("POST", Todos, Zutano);
        await Pedir("POST", Todos, """{"nombre":5,"telefono":"5598765432"}""");
        await Pedir("PUT", $"{Todos}/2", Zutano.Replace("2024", "1800", StringComparison.Ordinal));
        var rastreo = await Pedir("PUT", $"{Todos}/2", Zutano, "\"5598765432\"");
        await Pedir("DELETE", $"{Todos}/2");

        Assert.All(api.Registro, linea => Assert.DoesNotMatch("(?i)zutano|secreto|55987654|reservado|falso", linea.Texto));
        var lineas = api.Registro.Select(linea => linea.Texto).Where(texto => texto.Contains(" ms · Rastreo: ", StringComparison.Ordinal)).ToList();
        Assert.Equal(
            ["200", "500", "201", "409", "400", "400", "412", "204"],
            lineas.Select(linea => linea.Split(" · ")[2]));
        Assert.Contains("EmpleadosController.Actualizar", lineas[6], StringComparison.Ordinal);
        Assert.Contains(" · Id 2 · ", lineas[6], StringComparison.Ordinal);
        Assert.Contains(rastreo, lineas[6], StringComparison.Ordinal);

        async Task<string> Pedir(string metodo, string direccion, string? cuerpo = null, string? huella = null)
        {
            using var peticion = new HttpRequestMessage(new HttpMethod(metodo), new Uri(direccion, UriKind.Relative));
            peticion.Content = cuerpo is null ? null : new StringContent(cuerpo, Encoding.UTF8, "application/json");
            peticion.Headers.TryAddWithoutValidation("If-Match", huella);
            using var respuesta = await cliente.SendAsync(peticion, Cancelacion);
            var texto = await respuesta.Content.ReadAsStringAsync(Cancelacion);

            return texto.Contains("traceId", StringComparison.Ordinal)
                ? JsonSerializer.Deserialize<JsonElement>(texto).GetProperty("traceId").GetString()!
                : "";
        }
    }

    private static ApiDePrueba ConUnaPersona(RequestDelegate? falla = null)
    {
        var almacen = new RepositorioEnMemoria();
        almacen.Agregar(Ejemplos.Datos());
        return new ApiDePrueba(falla, almacen);
    }
}
