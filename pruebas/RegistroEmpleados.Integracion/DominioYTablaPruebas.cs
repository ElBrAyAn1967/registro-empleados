using System.Data;
using Microsoft.Data.SqlClient;
using RegistroEmpleados.Dominio;
using Xunit;

namespace RegistroEmpleados.Integracion;

/// <summary>
/// Las reglas están en el dominio y en la tabla. Aquí se comprueba que dicen lo mismo con los 65,536 caracteres posibles,
/// en medio del texto, repetidos, al principio y al final. La regla de la tabla se lee de la base; no se copia.
/// </summary>
public sealed class DominioYTablaPruebas(BaseDeDatos baseDeDatos)
{
    private static readonly DateOnly _hoy = DateOnly.FromDateTime(DateTime.UtcNow);

    [Theory]
    [InlineData("Nombre", "nvarchar(120) COLLATE Modern_Spanish_100_CI_AI", "A{0}b", "A{0}{0}b", "{0}b", "Ab{0}")]
    [InlineData("Puesto", "nvarchar(80)", "A{0}b", "A{0}{0}b", "{0}b", "1b{0}")]
    [InlineData("Telefono", "nvarchar(20)", "55123{0}5678", "{0}512345678", "551234567{0}", "+3491000010{0}")]
    public async Task ElDominioYLaTabla_AceptanLoMismo(string campo, string tipo, params string[] formas)
    {
        var textos = Enumerable.Range(0, char.MaxValue + 1)
            .SelectMany(codigo => formas.Select(forma => forma.Replace("{0}", ((char)codigo).ToString(), StringComparison.Ordinal)))
            .ToHashSet(StringComparer.Ordinal);
        var aceptados = textos.Select(texto => (Escrito: texto, Limpio: Limpiar(campo, texto))).Where(par => par.Limpio is not null).ToList();

        var segunLaTabla = await AceptaLaTablaAsync(campo, tipo, [.. textos.Union(aceptados.Select(par => par.Limpio!))]);

        var soloElDominio = aceptados.Where(par => !segunLaTabla.Contains(par.Limpio!)).Select(par => Codigos(par.Limpio!));
        var soloLaTabla = segunLaTabla.Except(aceptados.Select(par => par.Escrito)).Except(aceptados.Select(par => par.Limpio!)).Select(Codigos);

        Assert.True(aceptados.Count > 10, "El dominio debería aceptar algunos.");
        Assert.Empty(soloElDominio);
        Assert.Empty(soloLaTabla);
    }

    private static string? Limpiar(string campo, string texto)
    {
        DatosEmpleado.Validar(
            campo == "Nombre" ? texto : "Ana",
            campo == "Telefono" ? texto : "5512345678",
            campo == "Puesto" ? texto : "QA",
            _hoy,
            _hoy,
            out var datos,
            out _);

        return campo switch { "Nombre" => datos?.Nombre, "Telefono" => datos?.Telefono, _ => datos?.Puesto };
    }

    private async Task<HashSet<string>> AceptaLaTablaAsync(string campo, string tipo, IReadOnlyList<string> textos)
    {
        var cancelacion = TestContext.Current.CancellationToken;
        await using var conexion = new SqlConnection(baseDeDatos.CadenaAdministrador);
        await conexion.OpenAsync(cancelacion);

        await using (var crear = new SqlCommand($"CREATE TABLE #textos (Posicion int PRIMARY KEY, {campo} {tipo});", conexion))
        {
            await crear.ExecuteNonQueryAsync(cancelacion);
        }

        using var filas = new DataTable();
        filas.Columns.Add("Posicion", typeof(int));
        filas.Columns.Add(campo, typeof(string));
        for (var posicion = 0; posicion < textos.Count; posicion++)
        {
            filas.Rows.Add(posicion, textos[posicion]);
        }

        using (var copia = new SqlBulkCopy(conexion) { DestinationTableName = "#textos", BulkCopyTimeout = 60 })
        {
            await copia.WriteToServerAsync(filas, cancelacion);
        }

        var regla = await baseDeDatos.LeerAsync<string>(
            $"SELECT definition FROM sys.check_constraints WHERE name = N'CK_Empleados_{campo}_Valido';");
        await using var preguntar = new SqlCommand($"SELECT Posicion FROM #textos WHERE {regla};", conexion);
        await using var respuesta = await preguntar.ExecuteReaderAsync(cancelacion);

        var aceptados = new HashSet<string>(StringComparer.Ordinal);
        while (await respuesta.ReadAsync(cancelacion))
        {
            aceptados.Add(textos[respuesta.GetInt32(0)]);
        }

        return aceptados;
    }

    private static string Codigos(string texto) => string.Join(' ', texto.Select(signo => $"U+{(int)signo:X4}"));
}
