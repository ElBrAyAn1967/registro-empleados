using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RegistroEmpleados.Dominio;

namespace RegistroEmpleados.Aplicacion;

/// <summary>
/// Resume un empleado en un texto corto. Permite detectar que dos personas editan a la vez sin agregar columnas a la
/// tabla. Se calcula de los datos, así que vale lo mismo después de reiniciar o en otro servidor.
/// </summary>
internal static class Huella
{
    private const int BytesUsados = 16;

    public static string De(Empleado empleado)
    {
        // El salto de línea separa los datos y ninguno puede contenerlo: «Ana» + «Paz» nunca se confunde con «An» + «aPaz».
        var datos = string.Join(
            '\n',
            empleado.Id.ToString(CultureInfo.InvariantCulture),
            empleado.Nombre,
            empleado.Telefono,
            empleado.Puesto,
            empleado.FechaIngreso.ToString("O", CultureInfo.InvariantCulture));

        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(datos)).AsSpan(0, BytesUsados));
    }
}
