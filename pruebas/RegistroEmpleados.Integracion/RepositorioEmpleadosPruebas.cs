using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RegistroEmpleados.Aplicacion;
using RegistroEmpleados.Dominio;
using RegistroEmpleados.Infraestructura;
using Xunit;

namespace RegistroEmpleados.Integracion;

public sealed class RepositorioEmpleadosPruebas(BaseDeDatos baseDeDatos) : IAsyncLifetime
{
    private const string Telefono = "5512345678";

    private readonly ServiceProvider _servicios = baseDeDatos.Servicios();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await baseDeDatos.AdministrarAsync("DELETE dbo.Empleados;");

    public ValueTask DisposeAsync() => _servicios.DisposeAsync();

    [Fact]
    public async Task Agregar_AsignaElId_YGuardaCadaDatoCompleto()
    {
        var nuevo = new Empleado(Datos("Íñigo Ñáñez O'Farrill", "+34910000102", "Técnico C# / Almacén", new DateOnly(2024, 2, 29)));

        Assert.Equal(ResultadoGuardado.Guardado, await Peticion(r => r.AgregarAsync(nuevo, Cancelacion)));

        var guardado = await Buscar(nuevo.Id);
        Assert.True(nuevo.Id > 0);
        Assert.Equal(
            ("Íñigo Ñáñez O'Farrill", "+34910000102", "Técnico C# / Almacén", new DateOnly(2024, 2, 29)),
            (guardado!.Nombre, guardado.Telefono, guardado.Puesto, guardado.FechaIngreso));
    }

    [Fact]
    public async Task Listar_DaATodos_EnOrden()
    {
        var ids = new List<int>();
        foreach (var nombre in new[] { "Zoe Paz", "Ana Paz", "Leo Paz" })
        {
            ids.Add(await Agregar(nombre));
        }

        Assert.Equal(ids, (await Peticion(r => r.ListarAsync(Cancelacion))).Select(empleado => empleado.Id));
    }

    [Fact]
    public async Task QuienNoExiste_EsNulo() => Assert.Null(await Buscar(999_999));

    // Lo que decide es el nombre: ni otro teléfono, ni otro orden, ni otros signos lo hacen distinto.
    [Theory]
    [InlineData("Brian Jovany López-Pérez")]
    [InlineData("brian jovany lopez-perez")]
    [InlineData("BRIAN JOVANY LÓPEZ PÉREZ")]
    [InlineData("Lopez Perez Brian Jovany")]
    [InlineData("perez jovany lopez brian")]
    [InlineData("Pérez. Brian López Jovany.")]
    public async Task UnNombre_NoEntraDosVeces_YSePuedeSeguirTrabajando(string nombre)
    {
        await Agregar("Brian Jovany López-Pérez");

        await Peticion(async repositorio =>
        {
            var otro = new Empleado(Datos(nombre, "+34910000102", "Otro puesto", new DateOnly(2020, 1, 1)));
            Assert.Equal(ResultadoGuardado.Repetido, await repositorio.AgregarAsync(otro, Cancelacion));
            Assert.Equal(ResultadoGuardado.Guardado, await repositorio.AgregarAsync(new Empleado(Datos("Eva Paz")), Cancelacion));
            return 0;
        });

        Assert.Equal(2, await Cuantos());
    }

    [Theory]
    [InlineData("Ana Peña Paz")]
    [InlineData("Ana Ana Peña")]
    [InlineData("Ana Pena")]
    [InlineData("Anapeña")]
    [InlineData("Peña")]
    public async Task UnNombreParecido_SiEntra(string nombre)
    {
        await Agregar("Ana Peña");
        await Agregar(nombre);

        Assert.Equal(2, await Cuantos());
    }

    [Fact]
    public async Task CambiarElOrdenDelPropioNombre_SeGuarda()
    {
        var id = await Agregar("Ana López");

        Assert.Equal(ResultadoGuardado.Guardado, await Cambiar(id, Datos("López Ana")));
        Assert.Equal("López Ana", (await Buscar(id))!.Nombre);
    }

    // El nombre más largo posible y el de más palabras, que son los que más cuestan al ordenar.
    [Fact]
    public async Task LosNombresMasLargos_TambienSeComparan()
    {
        var palabras = Enumerable.Range(0, 60).Select(numero => ((char)('a' + (numero % 26))).ToString()).ToArray();
        await Agregar(string.Join(' ', palabras));
        await Agregar(new string('a', 120));

        var alReves = new Empleado(Datos(string.Join(' ', palabras.Reverse()), "+34910000102"));
        Assert.Equal(ResultadoGuardado.Repetido, await Peticion(r => r.AgregarAsync(alReves, Cancelacion)));
    }

    [Fact]
    public async Task Actualizar_GuardaLosCuatroDatos()
    {
        var id = await Agregar("Ana López");

        Assert.Equal(ResultadoGuardado.Guardado, await Cambiar(id, Datos("Eva Paz", "+34910000102", "Gerente", new DateOnly(2025, 6, 1))));

        var guardado = await Buscar(id);
        Assert.Equal(
            ("Eva Paz", "+34910000102", "Gerente", new DateOnly(2025, 6, 1)),
            (guardado!.Nombre, guardado.Telefono, guardado.Puesto, guardado.FechaIngreso));
    }

    [Fact]
    public async Task Actualizar_SoloTocaALaPersonaIndicada()
    {
        var otra = await Agregar("Eva Paz");
        var id = await Agregar("Ana López");

        await Cambiar(id, Datos("Ana Ruiz"));

        Assert.Equal("Eva Paz", (await Buscar(otra))!.Nombre);
    }

    [Fact]
    public async Task Actualizar_ConLosDatosDeOtraPersona_NoGuarda()
    {
        await Agregar("Ana López");
        var id = await Agregar("Eva Paz");

        Assert.Equal(ResultadoGuardado.Repetido, await Cambiar(id, Datos("ana lopez")));
        Assert.Equal("Eva Paz", (await Buscar(id))!.Nombre);
    }

    [Fact]
    public async Task CorregirSoloUnAcento_SeGuarda()
    {
        var id = await Agregar("Ana Lopez");

        Assert.Equal(ResultadoGuardado.Guardado, await Cambiar(id, Datos("Ana López")));
        Assert.Equal("Ana López", (await Buscar(id))!.Nombre);
    }

    // Cada fila cambia un solo dato mientras otra persona lo tenía abierto. Mayúsculas y acentos también cuentan.
    [Theory]
    [InlineData("Nombre = N'Ana Ruiz'")]
    [InlineData("Nombre = N'Ana Lopez'")]
    [InlineData("Nombre = N'ANA LÓPEZ'")]
    [InlineData("Telefono = N'5500000000'")]
    [InlineData("Puesto = N'analista'")]
    [InlineData("FechaIngreso = '20240116'")]
    public async Task SiAlguienCambioAlgoMientrasTanto_NoSePisa(string cambioAjeno)
    {
        var id = await Agregar("Ana López");

        await Peticion(async repositorio =>
        {
            var abierto = await repositorio.BuscarAsync(id, Cancelacion);
            await baseDeDatos.AdministrarAsync($"UPDATE dbo.Empleados SET {cambioAjeno} WHERE Id = {id};");

            abierto!.Actualizar(Datos("Eva Paz", puesto: "Gerente"));
            Assert.Equal(ResultadoGuardado.CambioMientrasTanto, await repositorio.ActualizarAsync(abierto, Cancelacion));

            var actual = await repositorio.BuscarAsync(id, Cancelacion);
            Assert.NotEqual("Eva Paz", actual!.Nombre);
            return 0;
        });

        await Peticion(async repositorio =>
        {
            var abierto = await repositorio.BuscarAsync(id, Cancelacion);
            await baseDeDatos.AdministrarAsync($"UPDATE dbo.Empleados SET Puesto = N'Otro' WHERE Id = {id};");

            Assert.Equal(ResultadoGuardado.CambioMientrasTanto, await repositorio.EliminarAsync(abierto!, Cancelacion));
            return 0;
        });

        Assert.Equal(1, await Cuantos());
    }

    [Fact]
    public async Task Eliminar_QuitaSoloAEsaPersona_YLaSegundaVezYaNoEsta()
    {
        await Agregar("Eva Paz");
        var id = await Agregar("Ana López");

        await Peticion(async repositorio =>
        {
            var abierto = await repositorio.BuscarAsync(id, Cancelacion);
            Assert.Equal(ResultadoGuardado.Guardado, await repositorio.EliminarAsync(abierto!, Cancelacion));
            Assert.Equal(ResultadoGuardado.CambioMientrasTanto, await repositorio.EliminarAsync(abierto!, Cancelacion));
            Assert.Null(await repositorio.BuscarAsync(id, Cancelacion));
            return 0;
        });

        Assert.Equal(1, await Cuantos());
    }

    [Fact]
    public async Task VeinteALaVez_SobreLaMismaPersona_SoloGanaUna()
    {
        var id = await Agregar("Ana López");
        var faltan = 20;
        var todasAbiertas = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var resultados = await Task.WhenAll(Enumerable.Range(1, 20).Select(numero => Task.Run(
            () => Peticion(async repositorio =>
            {
                var abierto = await repositorio.BuscarAsync(id, Cancelacion);
                if (Interlocked.Decrement(ref faltan) == 0)
                {
                    todasAbiertas.SetResult();
                }

                await todasAbiertas.Task.WaitAsync(TimeSpan.FromSeconds(20), Cancelacion);
                abierto!.Actualizar(Datos("Ana López", puesto: $"Puesto {numero}"));
                return await repositorio.ActualizarAsync(abierto, Cancelacion);
            }),
            Cancelacion)));

        Assert.Single(resultados, ResultadoGuardado.Guardado);
        Assert.Equal(19, resultados.Count(resultado => resultado == ResultadoGuardado.CambioMientrasTanto));
    }

    [Fact]
    public async Task VeinteALaVez_CreandoALaMismaPersona_SoloEntraUna()
    {
        var resultados = await Task.WhenAll(Enumerable.Range(1, 20).Select(numero => Task.Run(
            () => Peticion(repositorio => repositorio.AgregarAsync(
                new Empleado(Datos(numero % 2 == 0 ? "Ana López" : "lopez ana", $"55000000{numero:00}")), Cancelacion)),
            Cancelacion)));

        Assert.Single(resultados, ResultadoGuardado.Guardado);
        Assert.Equal(19, resultados.Count(resultado => resultado == ResultadoGuardado.Repetido));
        Assert.Equal(1, await Cuantos());
    }

    [Fact]
    public async Task UnaOrdenEscritaComoNombre_EsSoloTexto()
    {
        var id = await Agregar("DROP TABLE Empleados");

        Assert.Equal("DROP TABLE Empleados", (await Buscar(id))!.Nombre);
    }

    [Fact]
    public async Task LosRegistros_NoMuestranDatosPersonales()
    {
        using var registro = new RegistroEnMemoria();
        await using var servicios = baseDeDatos.Servicios(registro);
        var datos = Datos("Zutano Secreto", "5598765432", "Puesto Reservado");

        await Peticion(
            async repositorio =>
            {
                var nuevo = new Empleado(datos);
                await repositorio.AgregarAsync(nuevo, Cancelacion);
                await repositorio.AgregarAsync(new Empleado(datos), Cancelacion);
                var abierto = await repositorio.BuscarAsync(nuevo.Id, Cancelacion);
                abierto!.Actualizar(Datos("Zutano Oculto", "5598765433", "Puesto Reservado"));
                await repositorio.ActualizarAsync(abierto, Cancelacion);
                await repositorio.ListarAsync(Cancelacion);

                var otra = new Empleado(datos);
                await repositorio.AgregarAsync(otra, Cancelacion);
                abierto = await repositorio.BuscarAsync(otra.Id, Cancelacion);
                abierto!.Actualizar(Datos("Zutano Oculto", "5598765433", "Puesto Reservado"));
                Assert.Equal(ResultadoGuardado.Repetido, await repositorio.ActualizarAsync(abierto, Cancelacion));
                abierto = await repositorio.BuscarAsync(otra.Id, Cancelacion);
                return await repositorio.EliminarAsync(abierto!, Cancelacion);
            },
            servicios);

        Assert.Contains(registro.Lineas, linea => linea.Contains("INSERT INTO", StringComparison.Ordinal));
        Assert.All(
            registro.Lineas,
            linea => Assert.DoesNotMatch("(?i)zutano|secreto|oculto|55987654|reservado", linea));
    }

    [Fact]
    public async Task LaConexion_VaCifrada_AunqueSePidaLoContrario()
    {
        var sinCifrar = new SqlConnectionStringBuilder(baseDeDatos.Cadena) { Encrypt = false }.ConnectionString;
        await using var servicios = baseDeDatos.Servicios(cadena: sinCifrar);
        await Peticion(repositorio => repositorio.ListarAsync(Cancelacion), servicios);

        Assert.Equal("TRUE", await baseDeDatos.LeerAsync<string>("""
            SELECT MIN(CASE WHEN c.encrypt_option = 'TRUE' THEN 'TRUE' ELSE 'FALSE' END)
            FROM sys.dm_exec_connections AS c
            JOIN sys.dm_exec_sessions AS s ON s.session_id = c.session_id
            WHERE s.program_name = N'RegistroEmpleados' AND s.database_id = DB_ID();
            """));
    }

    [Fact]
    public async Task LaContrasena_NoQuedaEnLaConexionAbierta()
    {
        var pide = new SqlConnectionStringBuilder(baseDeDatos.Cadena) { PersistSecurityInfo = true };
        await using var servicios = baseDeDatos.Servicios(cadena: pide.ConnectionString);
        await using var ambito = servicios.CreateAsyncScope();
        var tipo = ambito.ServiceProvider.GetRequiredService<DbContextOptions>().ContextType;
        var contexto = (DbContext)ambito.ServiceProvider.GetRequiredService(tipo);

        await contexto.Database.OpenConnectionAsync(Cancelacion);

        Assert.DoesNotContain(pide.Password, contexto.Database.GetDbConnection().ConnectionString, StringComparison.Ordinal);
    }

    // El caso lento: alguien acepta la conexión y nunca contesta.
    [Fact]
    public async Task SiLaBaseNoContesta_SeDejaDeEsperar_YSinMostrarLaContrasena()
    {
        using var mudo = new TcpListener(IPAddress.Loopback, 0);
        mudo.Start();
        var cadena = new SqlConnectionStringBuilder(baseDeDatos.Cadena)
        {
            DataSource = $"127.0.0.1,{((IPEndPoint)mudo.LocalEndpoint).Port}",
            ConnectTimeout = 60,
        };
        await using var servicios = baseDeDatos.Servicios(cadena: cadena.ConnectionString);
        var reloj = Stopwatch.StartNew();

        var fallo = await Record.ExceptionAsync(() => Peticion(repositorio => repositorio.ListarAsync(Cancelacion), servicios));

        Assert.True(Assert.IsType<FallaDeBaseException>(fallo).NoDisponible);
        Assert.InRange(reloj.Elapsed, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(12));
        Assert.DoesNotContain(cadena.Password, fallo.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnaConsultaAtorada_SeCorta()
    {
        await Agregar("Ana López");
        await using var otra = new SqlConnection(baseDeDatos.CadenaAdministrador);
        await otra.OpenAsync(Cancelacion);
        await using var bloqueo = (SqlTransaction)await otra.BeginTransactionAsync(Cancelacion);
        await using var orden = new SqlCommand("UPDATE dbo.Empleados WITH (TABLOCKX) SET Puesto = N'Otro';", otra, bloqueo);
        await orden.ExecuteNonQueryAsync(Cancelacion);
        var reloj = Stopwatch.StartNew();

        var fallo = await Assert.ThrowsAsync<FallaDeBaseException>(
            () => Peticion(repositorio => repositorio.ListarAsync(Cancelacion)));

        Assert.True(fallo.NoDisponible);

        Assert.InRange(reloj.Elapsed, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(9));
    }

    [Theory]
    [InlineData("listar")]
    [InlineData("buscar")]
    [InlineData("agregar")]
    [InlineData("actualizar")]
    [InlineData("eliminar")]
    public async Task SiQuienLoPidioSeVaAMediaOrden_EsCancelacion_YNoFalla(string operacion)
    {
        var id = await Agregar("Ana López");
        await using var otra = new SqlConnection(baseDeDatos.CadenaAdministrador);
        await otra.OpenAsync(Cancelacion);

        await Peticion(async repositorio =>
        {
            var abierto = await repositorio.BuscarAsync(id, Cancelacion);
            abierto!.Actualizar(Datos("Ana Ruiz"));

            // Mientras esta transacción siga abierta, nadie más puede leer ni escribir la tabla.
            await using var bloqueo = (SqlTransaction)await otra.BeginTransactionAsync(Cancelacion);
            await using var orden = new SqlCommand("SELECT COUNT(*) FROM dbo.Empleados WITH (TABLOCKX);", otra, bloqueo);
            await orden.ExecuteScalarAsync(Cancelacion);
            using var seVa = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            var reloj = Stopwatch.StartNew();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operacion switch
            {
                "listar" => repositorio.ListarAsync(seVa.Token),
                "buscar" => repositorio.BuscarAsync(id, seVa.Token),
                "agregar" => repositorio.AgregarAsync(new Empleado(Datos("Eva Paz")), seVa.Token),
                "actualizar" => repositorio.ActualizarAsync(abierto, seVa.Token),
                _ => repositorio.EliminarAsync(abierto, seVa.Token),
            });

            // La orden se corta al irse la persona, no al agotarse sus 5 segundos.
            Assert.InRange(reloj.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(4));
            return 0;
        });

        Assert.Equal("Ana López", (await Buscar(id))!.Nombre);
        Assert.Equal(1, await Cuantos());
    }

    [Fact]
    public async Task SiLaBaseNoDejaEntrar_NoEstaDisponible_YElRegistroDicePorQue()
    {
        var otraClave = new SqlConnectionStringBuilder(baseDeDatos.Cadena) { Password = "No-Es-La-Clave-1" };
        await using var servicios = baseDeDatos.Servicios(cadena: otraClave.ConnectionString);

        var fallo = await Assert.ThrowsAsync<FallaDeBaseException>(
            () => Peticion(repositorio => repositorio.ListarAsync(Cancelacion), servicios));

        Assert.True(fallo.NoDisponible);
        Assert.Contains("Login failed", fallo.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(otraClave.Password, fallo.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CuandoLaBaseVuelve_SeVuelveEnSeguida()
    {
        await Peticion(repositorio => repositorio.ListarAsync(Cancelacion));
        await baseDeDatos.ApagarAsync();

        try
        {
            for (var vez = 0; vez < 3; vez++)
            {
                await Assert.ThrowsAsync<FallaDeBaseException>(() => Peticion(r => r.ListarAsync(Cancelacion)));
            }
        }
        finally
        {
            await baseDeDatos.EncenderAsync();
        }

        Assert.Empty(await Peticion(repositorio => repositorio.ListarAsync(Cancelacion)));
    }

    // Un disparador que repite el nombre en su error: el peor mensaje que SQL Server podría dar. Con gravedad 16 la culpa
    // es de la orden; con 17, del servidor.
    [Theory]
    [InlineData(16, false)]
    [InlineData(17, true)]
    public async Task ElMensajeDeSql_NoSaleDeEstaCapa_NiConElNombreAdentro(int gravedad, bool noDisponible)
    {
        var id = await Agregar("Ana López");

        var fallo = await ConDisparador(
            $"""
            DECLARE @queja nvarchar(200) = (SELECT CONCAT(Nombre, N' ', Telefono) FROM inserted);
            RAISERROR (@queja, {gravedad}, 1);
            ROLLBACK;
            """,
            () => Assert.ThrowsAsync<FallaDeBaseException>(() => Cambiar(id, Datos("Ana Ruiz"))));

        Assert.Equal(noDisponible, fallo.NoDisponible);
        Assert.Contains("50000", fallo.Message, StringComparison.Ordinal);
        Assert.DoesNotMatch("Ana|5512345678", fallo.ToString());
    }

    // Dos órdenes que se esperan una a la otra: SQL Server sacrifica una, y repetirla más tarde sí funciona. Los busca cada
    // 5 segundos, así que a veces se agota antes el tiempo de la orden. Por eso se intenta hasta tres veces.
    [Fact]
    public async Task UnInterbloqueo_EsPasajero()
    {
        var ajeno = await Agregar("Eva Paz");
        var id = await Agregar("Ana López");
        FallaDeBaseException fallo;
        var intentos = 0;

        do
        {
            fallo = await ConDisparador(
                $"SET DEADLOCK_PRIORITY LOW; UPDATE dbo.Empleados SET Puesto = N'Otro' WHERE Id = {ajeno};",
                Cruzar);
            Assert.True(fallo.NoDisponible);
            Assert.Matches("error (1205|-2)\\.", fallo.Message);
        }
        while (!fallo.Message.Contains("1205", StringComparison.Ordinal) && ++intentos < 3);

        async Task<FallaDeBaseException> Cruzar()
        {
            await using var otra = new SqlConnection(baseDeDatos.CadenaAdministrador);
            await otra.OpenAsync(Cancelacion);
            await using var orden = otra.CreateCommand();
            orden.CommandText = $"BEGIN TRAN; UPDATE dbo.Empleados SET FechaIngreso = '20240101' WHERE Id = {ajeno};";
            await orden.ExecuteNonQueryAsync(Cancelacion);

            var sacrificada = Assert.ThrowsAsync<FallaDeBaseException>(() => Cambiar(id, Datos("Ana Ruiz")));
            await Task.Delay(TimeSpan.FromSeconds(0.5), Cancelacion);
            orden.CommandText = $"UPDATE dbo.Empleados SET FechaIngreso = '20240101' WHERE Id = {id}; ROLLBACK;";
            await orden.ExecuteNonQueryAsync(Cancelacion);
            return await sacrificada;
        }
    }

    [Fact]
    public async Task SiQuienLoPidioSeVaMientrasConecta_EsCancelacion_YNoFalla()
    {
        using var mudo = new TcpListener(IPAddress.Loopback, 0);
        mudo.Start();
        var cadena = new SqlConnectionStringBuilder(baseDeDatos.Cadena)
        {
            DataSource = $"127.0.0.1,{((IPEndPoint)mudo.LocalEndpoint).Port}",
        };
        await using var servicios = baseDeDatos.Servicios(cadena: cadena.ConnectionString);
        using var seVa = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Peticion(repositorio => repositorio.ListarAsync(seVa.Token), servicios));
    }

    [Fact]
    public async Task SiQuienLoPidioYaNoEspera_NoSeGuarda()
    {
        using var yaNo = new CancellationTokenSource();
        await yaNo.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Peticion(repositorio => repositorio.AgregarAsync(new Empleado(Datos("Ana López")), yaNo.Token)));

        Assert.Equal(0, await Cuantos());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("Server=x;Clave Secreta=Abc123;esto no")]
    [InlineData("Server=x;Connect Timeout=Abc123")]
    public void UnaCadenaMalEscrita_LoDice_SinRepetirla(string? cadena)
    {
        var fallo = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AgregarInfraestructura(cadena));

        Assert.Contains("cadena de conexión", fallo.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Abc123", fallo.ToString(), StringComparison.Ordinal);
    }

    private static DatosEmpleado Datos(
        string nombre, string telefono = Telefono, string puesto = "Analista", DateOnly? fecha = null)
    {
        DatosEmpleado.Validar(
            nombre, telefono, puesto, fecha ?? new DateOnly(2024, 1, 15), new DateOnly(2026, 12, 30), out var datos, out _);
        return Assert.IsType<DatosEmpleado>(datos);
    }

    private async Task<int> Agregar(string nombre)
    {
        var nuevo = new Empleado(Datos(nombre));
        Assert.Equal(ResultadoGuardado.Guardado, await Peticion(r => r.AgregarAsync(nuevo, Cancelacion)));
        return nuevo.Id;
    }

    private Task<ResultadoGuardado> Cambiar(int id, DatosEmpleado datos) => Peticion(async repositorio =>
    {
        var abierto = await repositorio.BuscarAsync(id, Cancelacion);
        abierto!.Actualizar(datos);
        return await repositorio.ActualizarAsync(abierto, Cancelacion);
    });

    private async Task<T> ConDisparador<T>(string alActualizar, Func<Task<T>> hacer)
    {
        await baseDeDatos.AdministrarAsync($"CREATE TRIGGER dbo.Prueba ON dbo.Empleados AFTER UPDATE AS BEGIN {alActualizar} END;");

        try
        {
            return await hacer();
        }
        finally
        {
            await baseDeDatos.AdministrarAsync("DROP TRIGGER dbo.Prueba;");
        }
    }

    private Task<Empleado?> Buscar(int id) => Peticion(repositorio => repositorio.BuscarAsync(id, Cancelacion));

    private Task<int> Cuantos() => baseDeDatos.LeerAsync<int>("SELECT COUNT(*) FROM dbo.Empleados;");

    // Cada llamada es una petición aparte, con su propio contexto, como en la API.
    private async Task<T> Peticion<T>(Func<IRepositorioEmpleados, Task<T>> hacer, ServiceProvider? servicios = null)
    {
        await using var ambito = (servicios ?? _servicios).CreateAsyncScope();
        return await hacer(ambito.ServiceProvider.GetRequiredService<IRepositorioEmpleados>());
    }

    private sealed class RegistroEnMemoria : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lineas { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lineas.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
