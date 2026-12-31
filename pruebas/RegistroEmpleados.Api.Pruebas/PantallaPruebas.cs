using System.Net;
using Xunit;

namespace RegistroEmpleados.Api.Pruebas;

public sealed class PantallaPruebas : IDisposable
{
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("pantalla");

    public PantallaPruebas()
    {
        File.WriteAllText(Path.Combine(_carpeta.FullName, "index.html"), "<h1>Registro de empleados</h1>");
        _carpeta.CreateSubdirectory("assets");
        File.WriteAllText(Path.Combine(_carpeta.FullName, "assets", "index.js"), "void 0;");
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public void Dispose() => _carpeta.Delete(recursive: true);

    [Theory]
    [InlineData("/", "text/html")]
    [InlineData("/assets/index.js", "text/javascript")]
    public async Task LaApiEntregaLaPantalla_ConSusEncabezados(string direccion, string tipo)
    {
        await using var api = new ApiDePrueba(pantalla: _carpeta.FullName);
        using var cliente = api.CreateClient();

        using var respuesta = await cliente.GetAsync(new Uri(direccion, UriKind.Relative), Cancelacion);

        Assert.Equal((HttpStatusCode.OK, tipo), (respuesta.StatusCode, respuesta.Content.Headers.ContentType?.MediaType));
        Assert.Contains("script-src 'self'", respuesta.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Theory]
    [InlineData("/no-existe")]
    [InlineData("/assets/")]
    [InlineData("/../appsettings.json")]
    [InlineData("/%2e%2e/appsettings.json")]
    [InlineData("/assets/..%2f..%2fappsettings.json")]
    [InlineData("/appsettings.json")]
    public async Task LoDemas_Es404_ComoSiempre(string direccion)
    {
        await using var api = new ApiDePrueba(pantalla: _carpeta.FullName);
        using var cliente = api.CreateClient();

        using var respuesta = await cliente.GetAsync(new Uri($"http://localhost{direccion}"), Cancelacion);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task SinPantallaCompilada_LaApiFuncionaIgual()
    {
        await using var api = new ApiDePrueba();
        using var cliente = api.CreateClient();

        using var inicio = await cliente.GetAsync(new Uri("/", UriKind.Relative), Cancelacion);
        using var viva = await cliente.GetAsync(new Uri("/salud/viva", UriKind.Relative), Cancelacion);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.OK), (inicio.StatusCode, viva.StatusCode));
    }
}
