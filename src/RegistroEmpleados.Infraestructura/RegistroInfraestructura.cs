using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using RegistroEmpleados.Aplicacion;

namespace RegistroEmpleados.Infraestructura;

public static class RegistroInfraestructura
{
    private const int SegundosParaConectar = 5;
    private const int SegundosPorConsulta = 5;

    /// <summary>Conecta la aplicación con SQL Server.</summary>
    /// <param name="servicios">Los servicios de la aplicación.</param>
    /// <param name="cadenaConexion">Puede llevar una contraseña: nunca se escribe en un error ni en un registro.</param>
    public static IServiceCollection AgregarInfraestructura(this IServiceCollection servicios, string? cadenaConexion)
    {
        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            throw new InvalidOperationException(
                "Falta la cadena de conexión. Escríbala en ConnectionStrings:RegistroEmpleados o en la variable "
                + "ConnectionStrings__RegistroEmpleados.");
        }

        var conexion = Asegurar(cadenaConexion);

        // Al rechazar un dato, SQL Server lo repite en su mensaje («duplicate key value is (Ana López, 55…)») y EF lo
        // copiaría al registro. Se calla ese aviso; el error sigue llegando a quien llamó.
        servicios.AddDbContext<ContextoEmpleados>(opciones => opciones
            .UseSqlServer(conexion, sql => sql.CommandTimeout(SegundosPorConsulta))
            .ConfigureWarnings(avisos => avisos.Ignore(CoreEventId.SaveChangesFailed)));
        servicios.AddScoped<IRepositorioEmpleados, RepositorioEmpleados>();

        return servicios;
    }

    /// <summary>Lo que no depende de quien configure: la conexión va cifrada, no espera de más y no guarda la contraseña.</summary>
    private static string Asegurar(string cadenaConexion)
    {
        SqlConnectionStringBuilder partes;

        try
        {
            partes = new SqlConnectionStringBuilder(cadenaConexion);
        }
        catch (Exception error) when (error is ArgumentException or FormatException or OverflowException)
        {
            // El error original puede repetir un pedazo de la cadena, así que no se conserva.
            throw new InvalidOperationException("La cadena de conexión no tiene un formato válido.");
        }

        if (partes.Encrypt == SqlConnectionEncryptOption.Optional)
        {
            partes.Encrypt = SqlConnectionEncryptOption.Mandatory;
        }

        partes.ApplicationName = "RegistroEmpleados";
        partes.ConnectTimeout = SegundosParaConectar;
        partes.PersistSecurityInfo = false;

        // Si la base falla, el conector deja de intentarlo hasta por un minuto. Así vuelve en cuanto la base vuelve.
        partes.PoolBlockingPeriod = PoolBlockingPeriod.NeverBlock;

        return partes.ConnectionString;
    }
}
