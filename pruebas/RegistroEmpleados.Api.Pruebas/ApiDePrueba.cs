using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using RegistroEmpleados.Aplicacion;

namespace RegistroEmpleados.Api.Pruebas;

/// <summary>La API tal como arranca. Sin un almacén de mentira, su base de datos está apagada.</summary>
/// <param name="falla">Una última parada para lo que ninguna dirección atiende: aquí falla lo que la prueba pida.</param>
/// <param name="almacen">Guarda en memoria, en lugar de SQL Server.</param>
/// <param name="cadena">La cadena de conexión con la que arranca.</param>
/// <param name="entorno">Production o Development.</param>
/// <param name="pantalla">La carpeta de la pantalla compilada, si la hay.</param>
internal sealed class ApiDePrueba(
    RequestDelegate? falla = null,
    IRepositorioEmpleados? almacen = null,
    string cadena = ApiDePrueba.BaseApagada,
    string entorno = "Production",
    string? pantalla = null)
    : WebApplicationFactory<Program>
{
    /// <summary>Encabezado con el que una prueba simula otro equipo.</summary>
    public const string Equipo = "X-Prueba-Equipo";

    public const string Clave = "Clave-Que-Nadie-Debe-Ver-1";

    private const string BaseApagada = $"Server=127.0.0.1,1;Database=Interna;User Id=quien;Password={Clave}";

    /// <summary>Todo lo que se escribió en el registro, de cualquier parte del programa.</summary>
    public ConcurrentQueue<(LogLevel Nivel, string Texto)> Registro { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(entorno);
        builder.UseSetting("ConnectionStrings:RegistroEmpleados", cadena);
        if (pantalla is not null)
        {
            builder.UseWebRoot(pantalla);
        }

        builder.ConfigureLogging(registro => registro
            .ClearProviders()
            .SetMinimumLevel(LogLevel.Debug)
            .AddProvider(new Escucha(Registro)));
        builder.ConfigureServices(coleccion =>
        {
            coleccion.AddSingleton<IStartupFilter>(new Alrededor(falla));

            if (almacen is not null)
            {
                coleccion.AddSingleton(almacen);
            }
        });
    }

    private sealed class Alrededor(RequestDelegate? falla) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => api =>
        {
            // Antes de la API: desde qué equipo se conecta quien llama.
            api.Use((http, siguiente) =>
            {
                if (IPAddress.TryParse(http.Request.Headers[Equipo], out var direccion))
                {
                    http.Connection.RemoteIpAddress = direccion;
                }

                return siguiente(http);
            });

            next(api);

            // Después: lo que ninguna dirección atiende llega hasta aquí, ya dentro del manejo de errores.
            if (falla is not null)
            {
                api.Run(falla);
            }
        };
    }

    private sealed class Escucha(ConcurrentQueue<(LogLevel Nivel, string Texto)> registro) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            registro.Enqueue((logLevel, $"{formatter(state, exception)} {exception}"));

        public void Dispose()
        {
        }
    }
}
