using System.Text;

namespace RegistroEmpleados.Dominio;

/// <summary>Deja en una sola forma lo que las personas escriben o pegan de otros programas.</summary>
internal static class Texto
{
    /// <summary>
    /// Une los acentos sueltos con su letra, quita los espacios de los extremos y junta los repetidos. Cuentan como
    /// espacio las tabulaciones, los saltos de línea y el espacio duro de Word y Excel. Los apóstrofos y guiones
    /// tipográficos se cambian por los del teclado. No corrige nada más: lo que no se admite se rechaza, no se borra.
    /// </summary>
    public static string Limpiar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return "";
        }

        var unido = texto.All(SePuedeUnir) ? texto.Normalize(NormalizationForm.FormC) : texto;
        var limpio = new StringBuilder(unido.Length);

        foreach (var signo in unido)
        {
            if (!char.IsWhiteSpace(signo))
            {
                limpio.Append(signo switch { '‘' or '’' => '\'', '‐' or '‑' or '–' => '-', _ => signo });
            }
            else if (limpio.Length > 0 && limpio[^1] != ' ')
            {
                limpio.Append(' ');
            }
        }

        return limpio.ToString().TrimEnd(' ');
    }

    // Normalizar falla, en vez de responder, con medio emoji y con U+FFFE y U+FFFF, que no son caracteres. Con ellos el
    // texto se deja como está y las reglas lo rechazan.
    private static bool SePuedeUnir(char signo) => !char.IsSurrogate(signo) && signo < '\uFFFE';

    /// <summary>Letras latinas con cualquier acento. Son los mismos rangos que usa la tabla Empleados.</summary>
    public static bool EsLetra(char signo) => signo
        is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z')
        or (>= 'À' and <= 'Ö') or (>= 'Ø' and <= 'ö') or (>= 'ø' and <= 'ɏ')
        or (>= 'Ḁ' and <= 'ẛ') or (>= 'Ạ' and <= 'ỹ');

    public static bool SoloTiene(string texto, string signos) =>
        texto.All(signo => EsLetra(signo) || signos.Contains(signo, StringComparison.Ordinal));
}
