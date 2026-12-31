using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace RegistroEmpleados.Integracion;

/// <summary>Todo junto: la API como arranca, el usuario de permisos mínimos y un SQL Server de verdad.</summary>
public sealed class ApiPruebas(BaseDeDatos baseDeDatos) : IAsyncLifetime
{
    private const string Todos = "/api/empleados";

    private readonly WebApplicationFactory<Program> _api = new WebApplicationFactory<Program>().WithWebHostBuilder(
        servidor => servidor.UseSetting("ConnectionStrings:RegistroEmpleados", baseDeDatos.Cadena));

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await baseDeDatos.AdministrarAsync("DELETE dbo.Empleados;");

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task ElRecorridoCompleto()
    {
        using var cliente = _api.CreateClient();

        using var creado = await cliente.PostAsJsonAsync(Todos, Persona("José Ñáñez"), Cancelacion);
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var direccion = creado.Headers.Location!;

        using var repetido = await cliente.PostAsJsonAsync(Todos, Persona("JOSE ÑAÑEZ"), Cancelacion);
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        using var editado = await Editar(cliente, direccion, Persona("José Núñez"), creado.Headers.ETag!);
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);

        using var tarde = await Editar(cliente, direccion, Persona("Otro Nombre"), creado.Headers.ETag!);
        Assert.Equal(HttpStatusCode.PreconditionFailed, tarde.StatusCode);

        var lista = await cliente.GetFromJsonAsync<JsonElement>(Todos, Cancelacion);
        Assert.Equal("José Núñez", Assert.Single(lista.EnumerateArray()).GetProperty("nombre").GetString());

        using var borrado = await cliente.DeleteAsync(direccion, Cancelacion);
        Assert.Equal(HttpStatusCode.NoContent, borrado.StatusCode);

        using var yaNoEsta = await cliente.GetAsync(direccion, Cancelacion);
        Assert.Equal(HttpStatusCode.NotFound, yaNoEsta.StatusCode);
    }

    [Fact]
    public async Task ConLaBaseEncendida_EstaLista()
    {
        using var cliente = _api.CreateClient();

        Assert.Equal("""{"estado":"bien"}""", await cliente.GetStringAsync(new Uri("/salud/lista", UriKind.Relative), Cancelacion));
    }

    [Fact]
    public async Task VeinteALaVez_ConLaMismaHuella_SoloGuardaUna()
    {
        using var cliente = _api.CreateClient();
        using var creado = await cliente.PostAsJsonAsync(Todos, Persona("Ana López"), Cancelacion);

        var estados = await Task.WhenAll(Enumerable.Range(1, 20).Select(async numero =>
        {
            using var respuesta = await Editar(
                cliente, creado.Headers.Location!, Persona("Ana López", $"Puesto {numero}"), creado.Headers.ETag!);
            return respuesta.StatusCode;
        }));

        Assert.Single(estados, HttpStatusCode.OK);
        Assert.Equal(19, estados.Count(estado => estado == HttpStatusCode.PreconditionFailed));
    }

    private static object Persona(string nombre, string puesto = "Analista") =>
        new { nombre, telefono = "55 1234 5678", puesto, fechaIngreso = "2024-01-15" };

    private static async Task<HttpResponseMessage> Editar(
        HttpClient cliente, Uri direccion, object persona, EntityTagHeaderValue huella)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Put, direccion) { Content = JsonContent.Create(persona) };
        peticion.Headers.IfMatch.Add(huella);
        return await cliente.SendAsync(peticion, Cancelacion);
    }
}
