namespace RegistroEmpleados.Api.Proteccion;

/// <summary>Lo que cada respuesta le pide al navegador, también las de error.</summary>
internal static class Encabezados
{
    private const string Politica =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; "
        + "base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    public static void UsarEncabezados(this IApplicationBuilder api) => api.Use((http, siguiente) =>
    {
        // Al final y no ahora, porque el manejo de errores borra los encabezados que ya estén puestos.
        http.Response.OnStarting(() =>
        {
            var encabezados = http.Response.Headers;

            // Son datos personales: que no queden guardados en el equipo de quien los consulta.
            encabezados.CacheControl = "no-store";

            // La pantalla solo usa lo suyo: un código escrito dentro de un nombre no podría ejecutarse, ni otro sitio mostrarla.
            encabezados.XContentTypeOptions = "nosniff";
            encabezados.ContentSecurityPolicy = Politica;
            encabezados["Cross-Origin-Resource-Policy"] = "same-origin";
            encabezados["Referrer-Policy"] = "no-referrer";

            return Task.CompletedTask;
        });

        return siguiente(http);
    });
}
