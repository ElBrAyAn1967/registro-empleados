using RegistroEmpleados.Api;
using RegistroEmpleados.Api.Errores;
using RegistroEmpleados.Api.Proteccion;
using RegistroEmpleados.Aplicacion;
using RegistroEmpleados.Infraestructura;

var constructor = WebApplication.CreateBuilder(args);

constructor.AgregarLimites().Services
    .AgregarErrores()
    .AgregarSalud()
    .AgregarInfraestructura(constructor.Configuration.GetConnectionString("RegistroEmpleados"))
    .AddSingleton(TimeProvider.System)
    .AddScoped<ServicioEmpleados>()
    .AddControllers()
    .AddJsonOptions(opciones => FormatoJson.Aplicar(opciones.JsonSerializerOptions))
    .ConfigureApiBehaviorOptions(opciones => opciones.InvalidModelStateResponseFactory = CuerpoIlegible.Responder);

var api = constructor.Build();

// El orden importa: cada paso envuelve a los que siguen.
api.UsarEncabezados();
api.UsarPantalla();
api.UseMiddleware<RegistroDePeticiones>();
api.UsarErrores();
api.UsarLimites();

api.MapControllers();
api.UsarSalud();

api.Run();
