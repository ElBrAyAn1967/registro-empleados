using System.Diagnostics;

namespace RegistroEmpleados.Api.Proteccion;

/// <summary>
/// Una línea por petición: qué operación, sobre qué Id, cómo terminó y cuánto tardó. No escribe la dirección ni el cuerpo,
/// porque ahí puede venir el nombre o el teléfono de alguien.
/// </summary>
internal sealed partial class RegistroDePeticiones(RequestDelegate siguiente, ILogger<RegistroDePeticiones> registro)
{
    public async Task InvokeAsync(HttpContext http)
    {
        // Se toman antes: el manejo de errores los quita de la petición.
        var operacion = http.GetEndpoint()?.DisplayName ?? "sin nombre";
        var id = http.Request.RouteValues["id"] ?? "-";
        var inicio = Stopwatch.GetTimestamp();

        try
        {
            await siguiente(http);
        }
        finally
        {
            var tiempo = (long)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
            Atendida(operacion, id, http.Response.StatusCode, tiempo, http.TraceIdentifier);
        }
    }

    [LoggerMessage(LogLevel.Information, "{Operacion} · Id {Id} · {Estado} · {Milisegundos} ms · Rastreo: {Rastreo}")]
    private partial void Atendida(string operacion, object id, int estado, long milisegundos, string rastreo);
}
