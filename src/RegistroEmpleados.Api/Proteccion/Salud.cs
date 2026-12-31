using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RegistroEmpleados.Api.Errores;
using RegistroEmpleados.Aplicacion;

namespace RegistroEmpleados.Api.Proteccion;

/// <summary>
/// Dos preguntas distintas: «viva» dice si la API responde, y si no, hay que reiniciarla. «lista» dice si además puede
/// trabajar con la base; si no, reiniciar la API no sirve de nada.
/// </summary>
internal static class Salud
{
    public static IServiceCollection AgregarSalud(this IServiceCollection servicios)
    {
        servicios.AddHealthChecks().AddCheck<BaseContesta>("base");
        return servicios;
    }

    public static void UsarSalud(this IEndpointRouteBuilder api)
    {
        api.MapHealthChecks("/salud/viva", new HealthCheckOptions { Predicate = _ => false, ResponseWriter = Responder });
        api.MapHealthChecks("/salud/lista", new HealthCheckOptions { ResponseWriter = Responder });
    }

    private static Task Responder(HttpContext http, HealthReport informe) => informe.Status == HealthStatus.Healthy
        ? http.Response.WriteAsJsonAsync(new { estado = "bien" }, http.RequestAborted)
        : Problema.EscribirAsync(http, StatusCodes.Status503ServiceUnavailable);

    // Busca a alguien que no existe: comprueba la conexión, el permiso y la tabla sin leer datos de nadie.
    private sealed class BaseContesta(ServicioEmpleados servicio) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            await servicio.ObtenerAsync(0, cancellationToken);
            return HealthCheckResult.Healthy();
        }
    }
}
