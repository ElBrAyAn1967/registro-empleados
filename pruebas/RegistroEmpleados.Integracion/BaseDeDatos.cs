using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using RegistroEmpleados.Infraestructura;
using RegistroEmpleados.Integracion;
using Testcontainers.MsSql;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(BaseDeDatos))]
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace RegistroEmpleados.Integracion;

/// <summary>
/// Una base creada con los scripts que se entregan y usada con el usuario de permisos mínimos. Lleva otro nombre, y se
/// borra al terminar: nunca toca una base RegistroEmpleados que ya exista en el servidor.
/// </summary>
public sealed partial class BaseDeDatos : IAsyncLifetime
{
    private readonly string _nombre = $"PruebasEmpleados_{RandomNumberGenerator.GetHexString(8)}";
    private readonly string _clave = $"Aa1{RandomNumberGenerator.GetHexString(24)}";
    private MsSqlContainer? _contenedor;
    private string _servidor = "";

    private string Usuario => $"{_nombre}_app";

    /// <summary>Con el usuario de la aplicación.</summary>
    public string Cadena { get; private set; } = "";

    /// <summary>Con quien administra, para preparar casos y revisar lo que la aplicación no puede ver.</summary>
    public string CadenaAdministrador { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        _servidor = Environment.GetEnvironmentVariable("PRUEBAS_SQLSERVER") ?? await LevantarAsync();
        CadenaAdministrador = new SqlConnectionStringBuilder(_servidor) { InitialCatalog = _nombre }.ConnectionString;
        Cadena = new SqlConnectionStringBuilder(_servidor)
        {
            InitialCatalog = _nombre,
            IntegratedSecurity = false,
            UserID = Usuario,
            Password = _clave,
        }.ConnectionString;

        await EjecutarScriptAsync("01-esquema-y-datos.sql");
        await EjecutarScriptAsync("02-usuario-aplicacion.sql");
    }

    public async ValueTask DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        await EjecutarAsync(_servidor, $"""
            IF DB_ID(N'{_nombre}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_nombre}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_nombre}];
            END;
            IF SUSER_ID(N'{Usuario}') IS NOT NULL DROP LOGIN [{Usuario}];
            """);

        if (_contenedor is not null)
        {
            await _contenedor.DisposeAsync();
        }
    }

    /// <summary>La capa de infraestructura completa, como la arma la API. Cada ámbito es una petición distinta.</summary>
    public ServiceProvider Servicios(ILoggerProvider? registro = null, string? cadena = null)
    {
        var servicios = new ServiceCollection().AgregarInfraestructura(cadena ?? Cadena);

        if (registro is not null)
        {
            servicios.AddLogging(opciones => opciones.SetMinimumLevel(LogLevel.Trace).AddProvider(registro));
        }

        return servicios.BuildServiceProvider(validateScopes: true);
    }

    public Task AdministrarAsync(string orden) => EjecutarAsync(CadenaAdministrador, orden);

    public Task ApagarAsync() =>
        EjecutarAsync(_servidor, $"ALTER DATABASE [{_nombre}] SET OFFLINE WITH ROLLBACK IMMEDIATE;");

    public Task EncenderAsync() => EjecutarAsync(_servidor, $"ALTER DATABASE [{_nombre}] SET ONLINE;");

    public async Task<T> LeerAsync<T>(string consulta)
    {
        await using var conexion = new SqlConnection(CadenaAdministrador);
        await conexion.OpenAsync();
        await using var orden = new SqlCommand(consulta, conexion);

        return (T)(await orden.ExecuteScalarAsync())!;
    }

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex SeparadorDeLotes { get; }

    private static async Task EjecutarAsync(string cadena, params IEnumerable<string> lotes)
    {
        await using var conexion = new SqlConnection(cadena);
        await conexion.OpenAsync();

        foreach (var lote in lotes.Where(lote => !string.IsNullOrWhiteSpace(lote)))
        {
            await using var orden = new SqlCommand(lote, conexion);
            await orden.ExecuteNonQueryAsync();
        }
    }

    private async Task<string> LevantarAsync()
    {
        _contenedor = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await _contenedor.StartAsync();

        return _contenedor.GetConnectionString();
    }

    // Lo mismo que hace sqlcmd: separa por GO y sustituye la variable.
    private async Task EjecutarScriptAsync(string archivo)
    {
        var texto = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "base-de-datos", archivo));

        texto = texto
            .Replace("registro_empleados_app", Usuario, StringComparison.Ordinal)
            .Replace("RegistroEmpleados", _nombre, StringComparison.Ordinal)
            .Replace("N'$(ClaveAplicacion)'", $"N'{_clave}'", StringComparison.Ordinal);

        await EjecutarAsync(_servidor, SeparadorDeLotes.Split(texto));
    }
}
