using Microsoft.AspNetCore.Mvc;

namespace RegistroEmpleados.Api.Errores;

/// <summary>
/// Lo que recibe quien llama cuando algo no sale bien: siempre el mismo formato (RFC 9457), en español y con un número de
/// rastreo que también queda en el registro.
/// </summary>
internal static class Problema
{
    public static Task EscribirAsync(HttpContext http, int estado)
    {
        var problema = new ProblemDetails { Status = estado };
        Completar(http, problema);
        http.Response.StatusCode = estado;

        return http.Response.WriteAsJsonAsync(
            problema, options: null, contentType: "application/problem+json", http.RequestAborted);
    }

    public static void Completar(HttpContext http, ProblemDetails problema)
    {
        var (titulo, detalle) = Textos(problema.Status ?? http.Response.StatusCode);

        problema.Type = null;
        problema.Title = titulo;
        problema.Detail ??= detalle;
        problema.Extensions["traceId"] = http.TraceIdentifier;
    }

    private static (string Titulo, string Detalle) Textos(int estado) => estado switch
    {
        400 => ("Solicitud no válida", "Revise los datos enviados."),
        404 => ("No encontrado", "Lo que busca no existe o ya se eliminó."),
        405 => ("Operación no permitida", "Esta dirección no admite esa operación."),
        408 => ("Se agotó el tiempo", "Lo que envió tardó demasiado en llegar."),
        409 => ("Ya existe", "Ya hay un empleado con ese nombre. No cuentan las mayúsculas, los acentos ni el orden."),
        412 => ("Alguien lo cambió antes", "Otra persona modificó este registro. Revise cómo quedó y vuelva a intentarlo."),
        413 => ("Demasiado grande", "Lo que envió supera el tamaño permitido."),
        415 => ("Formato no admitido", "Envíe los datos como JSON."),
        429 => ("Demasiadas solicitudes", "Espere un momento y vuelva a intentarlo."),
        503 => ("Servicio no disponible", "No se pudo atender la solicitud. Intente de nuevo en unos minutos."),
        504 => ("Se agotó el tiempo", "La operación tardó demasiado. Revise si se completó antes de repetirla."),
        >= 500 => ("Error inesperado", "Algo falló de nuestro lado. Si vuelve a pasar, comparta el número de rastreo."),
        _ => ("Solicitud no válida", "No se pudo atender la solicitud."),
    };
}
