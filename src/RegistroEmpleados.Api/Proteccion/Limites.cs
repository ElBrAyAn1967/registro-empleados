using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.RateLimiting;

namespace RegistroEmpleados.Api.Proteccion;

/// <summary>Cuánto se puede pedir, para que nadie tumbe el servicio por error o a propósito.</summary>
internal static class Limites
{
    private const int BytesPorEnvio = 16 * 1024;
    private const int PeticionesPorMinuto = 300;
    private static readonly TimeSpan _porPeticion = TimeSpan.FromSeconds(10);

    public static WebApplicationBuilder AgregarLimites(this WebApplicationBuilder constructor)
    {
        constructor.WebHost.ConfigureKestrel(servidor =>
        {
            servidor.Limits.MaxRequestBodySize = BytesPorEnvio;
            servidor.AddServerHeader = false;
        });

        constructor.Services
            .Configure<HostFilteringOptions>(opciones => opciones.IncludeFailureMessage = false)
            .AddRequestTimeouts(opciones => opciones.DefaultPolicy = new RequestTimeoutPolicy
            {
                Timeout = _porPeticion,
                TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
            })
            .AddRateLimiter(opciones =>
            {
                opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                opciones.OnRejected = DecirCuandoVolver;
                opciones.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(PorEquipo);
            });

        return constructor;
    }

    public static void UsarLimites(this IApplicationBuilder api)
    {
        api.UseRateLimiter();
        api.UseRequestTimeouts();
    }

    // La dirección sale de la conexión. Un encabezado como X-Forwarded-For lo escribe quien llama, y no se le cree.
    private static RateLimitPartition<string> PorEquipo(HttpContext http) => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = PeticionesPorMinuto, Window = TimeSpan.FromMinutes(1) });

    private static ValueTask DecirCuandoVolver(OnRejectedContext rechazo, CancellationToken cancelacion)
    {
        if (rechazo.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
        {
            rechazo.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
    }
}
