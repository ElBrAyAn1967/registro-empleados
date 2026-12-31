using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using RegistroEmpleados.Aplicacion;

namespace RegistroEmpleados.Api.Errores;

/// <summary>
/// Responde cuando lo enviado no se puede leer: no es JSON, o un dato es de otro tipo. .NET lo explica en inglés y con
/// detalles internos; aquí se dice qué corregir. Las reglas de cada dato las revisa el dominio, no esto.
/// </summary>
internal static class CuerpoIlegible
{
    private static readonly Dictionary<string, string[]> _campos = typeof(SolicitudEmpleado)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .ToDictionary(
            campo => JsonNamingPolicy.CamelCase.ConvertName(campo.Name),
            campo => new[]
            {
                campo.PropertyType == typeof(DateOnly?)
                    ? "Escriba la fecha como AAAA-MM-DD, por ejemplo 2024-01-15."
                    : "Escriba este dato una sola vez y como texto, entre comillas.",
            });

    public static IActionResult Responder(ActionContext contexto)
    {
        // .NET señala el dato con su ruta dentro del JSON: «$.fechaIngreso».
        var errores = _campos
            .Where(campo => contexto.ModelState.ContainsKey($"$.{campo.Key}"))
            .ToDictionary(campo => campo.Key, campo => campo.Value);

        var problema = new ProblemDetails { Status = StatusCodes.Status400BadRequest };

        if (errores.Count > 0)
        {
            problema.Extensions["errors"] = errores;
        }
        else
        {
            problema.Detail = $"Envíe un objeto JSON con {string.Join(", ", _campos.Keys)}.";
        }

        Problema.Completar(contexto.HttpContext, problema);

        return new BadRequestObjectResult(problema);
    }
}
