using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace RegistroEmpleados.Api;

internal static class FormatoJson
{
    public static void Aplicar(JsonSerializerOptions opciones)
    {
        // «ó» viaja como «ó» y no como «\u00F3». Los signos de HTML se siguen escapando.
        opciones.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);

        // Con el mismo dato dos veces no se sabe cuál quiso enviar, así que se rechaza.
        opciones.AllowDuplicateProperties = false;
    }
}
