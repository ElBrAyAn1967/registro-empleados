# Registro de Empleados

Alta, consulta, edición y baja de empleados, con una API en **.NET 10**, una pantalla en **React** y **SQL Server**.

**Lopez Perez Brian Jovany** · [brayan002150@gmail.com](mailto:brayan002150@gmail.com) · [github.com/ElBrAyAn1967/registro-empleados](https://github.com/ElBrAyAn1967/registro-empleados)

| Lo que pide la prueba | Dónde está |
|---|---|
| Tabla `Empleados` con sus cinco campos | [`base-de-datos/01-esquema-y-datos.sql`](base-de-datos/01-esquema-y-datos.sql) |
| Crear, listar, actualizar y eliminar | [`EmpleadosController.cs`](src/RegistroEmpleados.Api/Controllers/EmpleadosController.cs) y [`ServicioEmpleados.cs`](src/RegistroEmpleados.Aplicacion/ServicioEmpleados.cs) |
| Validaciones | [`DatosEmpleado.cs`](src/RegistroEmpleados.Dominio/DatosEmpleado.cs), y otra vez en la tabla |
| Aviso si el `Id` no existe | 404 con un mensaje en español |
| Interfaz | [`web/`](web/), con React y TypeScript |
| Respaldo y script con registros | [`base-de-datos/`](base-de-datos/), con 5 empleados inventados |

Capturas: [lista](docs/capturas/lista.png) · [formulario](docs/capturas/formulario.png) · [celular](docs/capturas/celular.png) · [tema oscuro](docs/capturas/eliminar-oscuro.png)

## Levantarlo con Docker

Solo necesita [Docker Desktop](https://www.docker.com/products/docker-desktop/). En la carpeta del proyecto:

```
docker compose up --build
```

Cuando termine de arrancar, abra **http://localhost:8080**. La primera vez descarga las imágenes y tarda varios minutos.

- Crea la base con los cinco empleados. Las contraseñas se generan solas; no hay nada que configurar.
- `docker compose down` lo apaga y conserva los datos. Con `--volumes` también los borra.
- Si el puerto 8080 está ocupado, defina antes la variable `PUERTO`. En PowerShell: `$env:PUERTO = 8090`.

La imagen de SQL Server es de Microsoft; al usarla se aceptan [sus términos](https://go.microsoft.com/fwlink/?linkid=857698).

## Levantarlo a mano

### Versiones

| Herramienta | Versión |
|---|---|
| [SDK de .NET](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0 (probado con 10.0.405) |
| [Node.js](https://nodejs.org/) | **22.12 o posterior** (probado con 22 y 24). Se ve con `node -v` |
| React · TypeScript · Vite | 19.3 · 7.1 · 8.4; se instalan solos |
| SQL Server | 2019, 2022 o 2025, en cualquier edición |

Para abrir la solución en un editor se necesita Visual Studio 2026 o VS Code: Visual Studio 2022 no es compatible con .NET 10.

### 1 · La base de datos

**Con el script.** Abra `base-de-datos/01-esquema-y-datos.sql` en SQL Server Management Studio y presione F5. Se puede repetir: nunca borra ni cambia datos.

**O con el respaldo.** `RegistroEmpleados.bak` se hizo en SQL Server 2019, así que abre en 2019 y versiones posteriores. Cópielo a una carpeta que SQL Server pueda leer, como `C:\Respaldos`, y ejecute:

```sql
DECLARE @datos nvarchar(260) = CONVERT(nvarchar(260), SERVERPROPERTY('InstanceDefaultDataPath')) + N'RegistroEmpleados.mdf';
DECLARE @registro nvarchar(260) = CONVERT(nvarchar(260), SERVERPROPERTY('InstanceDefaultLogPath')) + N'RegistroEmpleados_log.ldf';

RESTORE DATABASE RegistroEmpleados FROM DISK = N'C:\Respaldos\RegistroEmpleados.bak'
WITH MOVE N'RegistroEmpleados' TO @datos, MOVE N'RegistroEmpleados_log' TO @registro, CHECKSUM;
```

### 2 · La cadena de conexión

Está en `src/RegistroEmpleados.Api/appsettings.Development.json` y entra con su cuenta de Windows, sin contraseña:

```json
"RegistroEmpleados": "Server=localhost;Database=RegistroEmpleados;Integrated Security=True;TrustServerCertificate=True"
```

Si su servidor tiene otro nombre, cambie `localhost`. Para SQL Server Express suele ser `localhost\\SQLEXPRESS`, con doble diagonal porque es JSON.

<details>
<summary>Entrar con un usuario de permisos mínimos (recomendado fuera de su equipo)</summary>

`base-de-datos/02-usuario-aplicacion.sql` crea `registro_empleados_app`, que solo puede leer y escribir en la tabla. El encabezado del archivo explica cómo pasarle la contraseña. Después, defina la cadena en una variable para no escribirla en ningún archivo:

```powershell
$env:ConnectionStrings__RegistroEmpleados = "Server=localhost;Database=RegistroEmpleados;User Id=registro_empleados_app;Password=<su contraseña>;TrustServerCertificate=True"
```

</details>

### 3 · La API

```
dotnet run --project src/RegistroEmpleados.Api
```

Queda en http://localhost:5080. Para comprobar que ya habla con la base, abra http://localhost:5080/salud/lista.

### 4 · La pantalla

En otra terminal:

```
cd web
npm ci
npm run dev
```

Abra **http://localhost:5173**.

## La API

| Operación | Bien | Si no se puede |
|---|---|---|
| `GET /api/empleados` | 200 | |
| `GET /api/empleados/{id}` | 200 | 404 |
| `POST /api/empleados` | 201 | 400 · 409 si ese nombre ya existe |
| `PUT /api/empleados/{id}` | 200 | 400 · 404 · 409 · 412 si alguien lo cambió antes |
| `DELETE /api/empleados/{id}` | 204 | 404 · 412 |

```
curl -X POST http://localhost:5080/api/empleados -H "Content-Type: application/json" -d "{\"nombre\":\"Luz Cruz\",\"telefono\":\"55 1234 5678\",\"puesto\":\"Analista\",\"fechaIngreso\":\"2025-03-10\"}"
```

Los errores usan el formato estándar `application/problem+json`, con un mensaje por campo y un número de rastreo que también queda en el registro.

**Reglas.** Todos los campos son obligatorios. El teléfono lleva 10 dígitos, o empieza con `+` y su clave si es de otro país. La fecha va de 1900 a un año después de hoy. El nombre no se repite, aunque cambien el teléfono, las mayúsculas, los acentos o el orden de las palabras: «Ana López Paz» y «lopez paz ana» son la misma persona.

## Cómo está organizado

```
base-de-datos/                        scripts y respaldo
src/
  RegistroEmpleados.Dominio/          qué es un empleado válido; no depende de nada
  RegistroEmpleados.Aplicacion/       las operaciones; solo conoce al dominio
  RegistroEmpleados.Infraestructura/  habla con SQL Server, con Entity Framework Core
  RegistroEmpleados.Api/              recibe, delega y responde
web/                                  la pantalla
pruebas/                              unitarias, de la API y de integración
```

Cada capa solo puede usar las que declara: si alguien las mezcla, no compila.

## Decisiones

- **SQL Server y `nvarchar`.** El enunciado sugiere `VARCHAR`; `nvarchar` conserva los mismos tamaños y guarda bien cualquier acento, sin depender de la configuración del servidor.
- **La tabla se define en el script, no con migraciones.** Así hay una sola fuente, y la base entregada no trae tablas de más.
- **Las reglas están en el dominio y en la tabla.** El dominio explica qué corregir; la tabla protege los datos aunque alguien escriba por otro lado. Una prueba compara ambas con los 65,536 caracteres posibles.
- **Dos personas editando a la vez no se pisan.** Cada empleado viaja con una huella de sus datos (`ETag`). Si cambió mientras tanto, la API responde 412 con los valores actuales. No hizo falta agregar columnas.
- **El nombre no se repite, y lo asegura la base.** Un `UNIQUE` normal no compara palabras en otro orden, y agregar una columna rompería los cinco campos pedidos. Por eso hay una vista indexada que lee cada nombre con sus palabras ordenadas. Consecuencia: dos personas que de verdad se llamen igual necesitan distinguirse en el nombre, por ejemplo con el segundo nombre.
- **Sin bibliotecas de más.** Con una entidad, MediatR o AutoMapper agregarían archivos sin quitar trabajo.

## Seguridad y datos personales

- Las consultas usan parámetros. Con Docker, la aplicación entra con un usuario que solo puede usar la tabla `Empleados`.
- Nombres y teléfonos no se escriben en los registros ni en los errores inesperados, ni se guardan en el navegador.
- Hay límites de tamaño (16 KB), de tiempo (10 s) y de peticiones (300 por minuto).
- Las conexiones con la base van cifradas siempre.

**No tiene inicio de sesión**, porque la prueba no lo pide. Por eso solo atiende dentro de la propia máquina. Antes de abrirlo a una red harían falta: usuarios y permisos, HTTPS, un certificado real en SQL Server (y quitar `TrustServerCertificate`), y definir cuánto tiempo se conservan los datos de quien se da de baja; aquí se borran de inmediato.

## Pruebas

```
dotnet test --project pruebas/RegistroEmpleados.Unitarias       117, sin nada más
dotnet test --project pruebas/RegistroEmpleados.Api.Pruebas     105, sin nada más
dotnet test --project pruebas/RegistroEmpleados.Integracion     58, con Docker encendido
```

Las de integración levantan su propio SQL Server. Sin Docker pueden usar uno existente, con su cadena de administrador en la variable `PRUEBAS_SQLSERVER`: crean una base con otro nombre y la borran al terminar.

En `web/`: `npm test` corre 85 pruebas y `npm run revisar` revisa el estilo y los tipos.

## Si algo falla

| Qué pasa | Qué revisar |
|---|---|
| La pantalla dice «Servicio no disponible» o no se pudo atender la solicitud | La API no llega a la base. En la terminal de la API aparece el motivo; casi siempre es el nombre del servidor en la cadena |
| La API no arranca y pide la cadena de conexión | Se ejecutó fuera de `dotnet run`, o sin el entorno `Development`. Defina `ConnectionStrings__RegistroEmpleados` |
| `Access is denied` al restaurar | SQL Server no puede leer esa carpeta. Copie el `.bak` a otra, como `C:\Respaldos` |
| `npm ci` termina en `EBADDEVENGINES`, o Vite dice `Cannot find native binding` | Su Node es anterior a 22.12. Actualícelo y repita `npm ci` |
| `Port 5173 is already in use` | Cierre el otro programa; ese puerto es fijo para que la pantalla encuentre a la API |
