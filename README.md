# Registro de Empleados

Alta, consulta, edición y baja de empleados, con una API en **.NET 10**, una pantalla en **React** y **SQL Server**.

**Lopez Perez Brian Jovany** · [brayan002150@gmail.com](mailto:brayan002150@gmail.com) · [github.com/ElBrAyAn1967/registro-empleados](https://github.com/ElBrAyAn1967/registro-empleados)

**[Ver la pantalla en línea](https://registro-empleados-wheat.vercel.app)**, sin instalar nada. Es una demostración con datos de ejemplo en el navegador; no usa la API ni la base. El programa completo se levanta con los pasos de abajo.

**Contenido:** [Los archivos](#los-archivos) · [Levantarlo con Docker](#levantarlo-con-docker) · [Levantarlo a mano](#levantarlo-a-mano) · [Arquitectura](#arquitectura) · [La API](#la-api) · [Decisiones](#decisiones) · [Seguridad](#seguridad-y-datos-personales) · [Pruebas](#pruebas) · [Si algo falla](#si-algo-falla)

| Lo que pide la prueba | Dónde está |
|---|---|
| Tabla `Empleados` con sus cinco campos | [`base-de-datos/01-esquema-y-datos.sql`](base-de-datos/01-esquema-y-datos.sql) |
| Crear, listar, actualizar y eliminar | [`EmpleadosController.cs`](src/RegistroEmpleados.Api/Controllers/EmpleadosController.cs) y [`ServicioEmpleados.cs`](src/RegistroEmpleados.Aplicacion/ServicioEmpleados.cs) |
| Validaciones | [`DatosEmpleado.cs`](src/RegistroEmpleados.Dominio/DatosEmpleado.cs), y otra vez en la tabla |
| Aviso si el `Id` no existe | 404 con un mensaje en español |
| Interfaz | [`web/`](web/), con React y TypeScript |
| Respaldo y script con registros | [`base-de-datos/`](base-de-datos/), con 5 empleados inventados |

Capturas: [lista](docs/capturas/lista.png) · [formulario](docs/capturas/formulario.png) · [celular](docs/capturas/celular.png) · [tema oscuro](docs/capturas/eliminar-oscuro.png)

## Los archivos

| Archivo | Qué hacer con él |
|---|---|
| `proyecto.zip` | Descomprímalo. Crea la carpeta `registro-empleados`, y **desde ella se escriben todas las órdenes de este documento** |
| `basedatos.zip` | Los dos scripts y el respaldo. Son los mismos que ya vienen en `registro-empleados/base-de-datos`; va aparte para revisar solo la base |
| `README.md` | Este documento, que también está dentro del proyecto. Los enlaces a archivos funcionan ahí y en GitHub |

Si prefiere GitHub: `git clone https://github.com/ElBrAyAn1967/registro-empleados.git`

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

## Arquitectura

Cuatro capas, cada una en su proyecto. Las dependencias apuntan hacia adentro: el dominio no conoce ni la web ni la base.

```
 Pantalla (React)  ──HTTP──►  Api  ──►  Aplicacion  ──►  Dominio
                                             ▲
                              SQL Server ◄── Infraestructura
```

Cada proyecto solo puede usar los que declara: si alguien mezcla las capas, no compila.

### Las carpetas

```
registro-empleados/
├── base-de-datos/                          los dos scripts y el respaldo .bak
├── src/
│   ├── RegistroEmpleados.Dominio/          qué es un empleado válido
│   ├── RegistroEmpleados.Aplicacion/       las cinco operaciones y qué necesitan de la base
│   ├── RegistroEmpleados.Infraestructura/  habla con SQL Server (Entity Framework)
│   └── RegistroEmpleados.Api/
│       ├── Controllers/                    las direcciones de la API
│       ├── Errores/                        convierte cada falla en una respuesta clara
│       ├── Proteccion/                     límites, encabezados, registro y salud
│       └── Program.cs                      el arranque: conecta todo
├── web/src/                                la pantalla: un archivo por componente
│   └── api/                                lo único que habla con el servidor
├── pruebas/
│   ├── RegistroEmpleados.Unitarias/        reglas y operaciones, sin base de datos
│   ├── RegistroEmpleados.Api.Pruebas/      lo que responde la API, sin base de datos
│   └── RegistroEmpleados.Integracion/      contra un SQL Server real
├── docker/                                 guiones que preparan la base en Docker
├── Dockerfile  ·  compose.yaml             para levantarlo todo con un comando
├── docs/capturas/                          imágenes de la pantalla
├── .github/workflows/                      las pruebas que corren en GitHub con cada cambio
└── Directory.*.props  ·  global.json       versiones y reglas comunes a todos los proyectos
```

### Dónde encontrar cada cosa

| Si busca… | Está en |
|---|---|
| Las reglas de cada campo y sus mensajes | [`Dominio/DatosEmpleado.cs`](src/RegistroEmpleados.Dominio/DatosEmpleado.cs) |
| Los pasos de crear, actualizar y eliminar | [`Aplicacion/ServicioEmpleados.cs`](src/RegistroEmpleados.Aplicacion/ServicioEmpleados.cs) |
| Las consultas a la base | [`Infraestructura/RepositorioEmpleados.cs`](src/RegistroEmpleados.Infraestructura/RepositorioEmpleados.cs) |
| Las direcciones y sus códigos | [`Api/Controllers/EmpleadosController.cs`](src/RegistroEmpleados.Api/Controllers/EmpleadosController.cs) |
| Los textos de los errores | [`Api/Errores/Problema.cs`](src/RegistroEmpleados.Api/Errores/Problema.cs) |
| Los límites de tamaño, tiempo y peticiones | [`Api/Proteccion/Limites.cs`](src/RegistroEmpleados.Api/Proteccion/Limites.cs) |
| La cadena de conexión | [`Api/appsettings.Development.json`](src/RegistroEmpleados.Api/appsettings.Development.json) |
| La tabla y la regla de nombres repetidos | [`base-de-datos/01-esquema-y-datos.sql`](base-de-datos/01-esquema-y-datos.sql) |
| La pantalla principal | [`web/src/RegistroEmpleados.tsx`](web/src/RegistroEmpleados.tsx) |
| El formulario | [`web/src/FormularioEmpleado.tsx`](web/src/FormularioEmpleado.tsx) |
| Las peticiones de la pantalla | [`web/src/api/empleados.ts`](web/src/api/empleados.ts) |

### Qué pasa al guardar un empleado

1. **[`FormularioEmpleado.tsx`](web/src/FormularioEmpleado.tsx)** revisa que no falte ningún dato.
2. **[`empleados.ts`](web/src/api/empleados.ts)** manda la petición a la API.
3. **[`EmpleadosController.cs`](src/RegistroEmpleados.Api/Controllers/EmpleadosController.cs)** la recibe y se la pasa al servicio. No decide nada.
4. **[`ServicioEmpleados.cs`](src/RegistroEmpleados.Aplicacion/ServicioEmpleados.cs)** pide validar los datos a **[`DatosEmpleado.cs`](src/RegistroEmpleados.Dominio/DatosEmpleado.cs)**. Si algo está mal, regresa con un mensaje por campo.
5. **[`RepositorioEmpleados.cs`](src/RegistroEmpleados.Infraestructura/RepositorioEmpleados.cs)** lo escribe en SQL Server, donde la tabla vuelve a comprobar las reglas.
6. El controlador responde 201, 400 o 409, y la pantalla muestra el resultado y vuelve a leer la lista.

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

| Qué prueban | Cuántas | Qué necesitan |
|---|---|---|
| Reglas y operaciones | 117 | solo .NET |
| Lo que responde la API | 105 | solo .NET |
| Integración, con un SQL Server real | 58 | Docker encendido |
| La pantalla | 85 | solo Node |

```
dotnet test --project pruebas/RegistroEmpleados.Unitarias
dotnet test --project pruebas/RegistroEmpleados.Api.Pruebas
dotnet test --project pruebas/RegistroEmpleados.Integracion
```

Las de integración levantan su propio SQL Server. Sin Docker pueden usar uno existente, con su cadena de administrador en la variable `PRUEBAS_SQLSERVER`: crean una base con otro nombre y la borran al terminar.

Las de la pantalla se corren dentro de `web/`, después de `npm ci`:

```
npm test
npm run revisar
```

La segunda revisa el estilo y los tipos.

## Si algo falla

| Qué pasa | Qué revisar |
|---|---|
| La pantalla dice «Servicio no disponible» o no se pudo atender la solicitud | La API no llega a la base. En la terminal de la API aparece el motivo; casi siempre es el nombre del servidor en la cadena |
| La API no arranca y pide la cadena de conexión | Se ejecutó fuera de `dotnet run`, o sin el entorno `Development`. Defina `ConnectionStrings__RegistroEmpleados` |
| `Access is denied` al restaurar | SQL Server no puede leer esa carpeta. Copie el `.bak` a otra, como `C:\Respaldos` |
| `npm ci` termina en `EBADDEVENGINES`, o Vite dice `Cannot find native binding` | Su Node es anterior a 22.12. Actualícelo y repita `npm ci` |
| `Port 5173 is already in use` | Cierre el otro programa; ese puerto es fijo para que la pantalla encuentre a la API |
