namespace RegistroEmpleados.Api;

/// <summary>
/// Entrega la pantalla ya compilada, si está en <c>wwwroot</c>. Al compartir dirección con la API, no hace falta abrirla a
/// otros sitios. Durante el desarrollo esa carpeta no existe y la pantalla la entrega Vite.
/// </summary>
internal static class Pantalla
{
    public static void UsarPantalla(this WebApplication api)
    {
        if (api.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists)
        {
            api.UseDefaultFiles();
            api.UseStaticFiles();
        }
    }
}
