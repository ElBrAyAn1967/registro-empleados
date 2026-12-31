using Microsoft.AspNetCore.Diagnostics;
using RegistroEmpleados.Aplicacion;

namespace RegistroEmpleados.Api.Errores;

/// <summary>
/// El único lugar que convierte una excepción en respuesta. Quien llama recibe un número de rastreo; el registro, con ese
/// mismo número, dice qué falló y dónde.
/// </summary>
internal sealed partial class ManejadorDeErrores(ILogger<ManejadorDeErrores> registro) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception error, CancellationToken cancelacion)
    {
        var estado = error switch
        {
            BadHttpRequestException solicitud => solicitud.StatusCode,
            FallaDeBaseException { NoDisponible: true } => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError,
        };

        if (estado >= StatusCodes.Status500InternalServerError)
        {
            // Para este momento, .NET ya quitó la operación de la petición; solo queda aquí.
            var operacion = http.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.DisplayName ?? "sin nombre";

            Registrar(operacion, http.TraceIdentifier, Describir(error));
        }

        await Problema.EscribirAsync(http, estado);

        return true;
    }

    // El mensaje de una excepción ajena puede repetir lo que alguien capturó. Su tipo y su pila bastan para encontrarla.
    private static string Describir(Exception error)
    {
        if (error is FallaDeBaseException)
        {
            return error.Message;
        }

        var causa = error.InnerException is null ? "" : $"{Environment.NewLine}Causa: {Describir(error.InnerException)}";

        return $"{error.GetType()}{Environment.NewLine}{error.StackTrace}{causa}";
    }

    [LoggerMessage(LogLevel.Error, "Falló la operación «{Operacion}». Rastreo: {Rastreo}. {Detalle}")]
    private partial void Registrar(string operacion, string rastreo, string detalle);
}
