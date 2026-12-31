namespace RegistroEmpleados.Api.Errores;

internal static class RegistroErrores
{
    public static IServiceCollection AgregarErrores(this IServiceCollection servicios) => servicios
        .AddExceptionHandler<ManejadorDeErrores>()
        .AddProblemDetails(opciones => opciones.CustomizeProblemDetails =
            contexto => Problema.Completar(contexto.HttpContext, contexto.ProblemDetails))
        .ConfigureHttpJsonOptions(opciones => FormatoJson.Aplicar(opciones.SerializerOptions));

    /// <summary>Va antes que todo lo demás: solo atrapa lo que ocurre después.</summary>
    public static void UsarErrores(this IApplicationBuilder api)
    {
        api.UseExceptionHandler();

        // Las respuestas de error sin contenido, como la de una dirección que no existe.
        api.UseStatusCodePages(pagina =>
            Problema.EscribirAsync(pagina.HttpContext, pagina.HttpContext.Response.StatusCode));
    }
}
