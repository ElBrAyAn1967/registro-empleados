using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using RegistroEmpleados.Aplicacion;

namespace RegistroEmpleados.Api.Controllers;

/// <summary>Las cinco operaciones por HTTP. No decide nada: recibe, delega en el servicio y traduce el resultado.</summary>
[ApiController]
[Route("api/empleados")]
[Consumes("application/json")]
public sealed class EmpleadosController(ServicioEmpleados servicio) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken cancelacion) =>
        Ok(await servicio.ListarAsync(cancelacion));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id, CancellationToken cancelacion) =>
        Responder(await servicio.ObtenerAsync(id, cancelacion), Ok);

    [HttpPost]
    public async Task<IActionResult> Crear(SolicitudEmpleado solicitud, CancellationToken cancelacion) =>
        Responder(
            await servicio.CrearAsync(solicitud, cancelacion),
            empleado => Created(Url.Action(nameof(Obtener), new { id = empleado!.Id }), empleado));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(
        int id,
        SolicitudEmpleado solicitud,
        [FromHeader(Name = "If-Match")] string? huella,
        CancellationToken cancelacion) =>
        Responder(await servicio.ActualizarAsync(id, solicitud, SinComillas(huella), cancelacion), Ok);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(
        int id, [FromHeader(Name = "If-Match")] string? huella, CancellationToken cancelacion) =>
        Responder(await servicio.EliminarAsync(id, SinComillas(huella), cancelacion), _ => NoContent());

    private IActionResult Responder(Resultado resultado, Func<EmpleadoVista?, IActionResult> siSalioBien)
    {
        if (resultado.Empleado is not null)
        {
            Response.Headers.ETag = $"\"{resultado.Empleado.Huella}\"";
        }

        return resultado.Estado switch
        {
            EstadoOperacion.Correcto => siSalioBien(resultado.Empleado),
            EstadoOperacion.DatosInvalidos => Falla(StatusCodes.Status400BadRequest, "errors", PorCampo(resultado.Errores)),
            EstadoOperacion.NoExiste => Falla(StatusCodes.Status404NotFound),
            EstadoOperacion.YaExiste => Falla(StatusCodes.Status409Conflict),
            EstadoOperacion.CambioAntes => Falla(StatusCodes.Status412PreconditionFailed, "empleado", resultado.Empleado),
            _ => throw new UnreachableException(),
        };
    }

    private ObjectResult Falla(int estado, string? nombre = null, object? valor = null) => Problem(
        statusCode: estado,
        extensions: nombre is null ? null : new Dictionary<string, object?> { [nombre] = valor });

    // Con los nombres que lleva el JSON: «fechaIngreso» y no «FechaIngreso».
    private static Dictionary<string, string[]> PorCampo(IReadOnlyDictionary<string, string> errores) =>
        errores.ToDictionary(error => JsonNamingPolicy.CamelCase.ConvertName(error.Key), error => new[] { error.Value });

    // «*» significa «cualquier versión», lo mismo que no mandar ninguna. Lo que no se entienda no coincide, y no se guarda.
    private static string? SinComillas(string? huella) => huella == "*" ? null : huella?.Trim('"');
}
