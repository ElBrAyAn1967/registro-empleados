/*
  Registro de Empleados · 02 · Usuario de la aplicación
  ─────────────────────────────────────────────────────
  Qué hace   Crea el usuario registro_empleados_app, que solo puede leer, agregar, cambiar y borrar filas de Empleados.
             No puede cambiar ni borrar la tabla, crear nada, ver otras bases ni administrar el servidor.
  Cuándo     Después de 01. Es opcional si la API entra con su cuenta de Windows.
  Repetible  Al ejecutarlo otra vez cambia la contraseña y deja en la base solo los permisos de este archivo.

  La contraseña nunca se escribe aquí: llega en la variable ClaveAplicacion.
  De 12 a 128 caracteres, con mayúsculas, minúsculas y números.
  ⚠ Sin apóstrofos ('): sqlcmd pega el valor tal cual dentro del script, y lo que siga a un apóstrofo se leería como código.

  PowerShell $clave = Read-Host 'Contraseña' -AsSecureString
             $env:ClaveAplicacion = [Net.NetworkCredential]::new('', $clave).Password
             sqlcmd -S localhost -E -C -b -i 02-usuario-aplicacion.sql
             Remove-Item Env:ClaveAplicacion
  SSMS       Activar Consulta > Modo SQLCMD y agregar arriba, sin guardarla:  :setvar ClaveAplicacion "..."

  El servidor debe aceptar usuarios de SQL Server («modo mixto»).
*/

SET NOCOUNT ON;
GO

USE RegistroEmpleados;
GO

-- Todo o nada: el usuario queda con sus permisos exactos, o no queda.
SET XACT_ABORT ON;

IF DB_NAME() <> N'RegistroEmpleados' OR OBJECT_ID(N'dbo.Empleados', N'U') IS NULL
    THROW 50002, N'Falta la base RegistroEmpleados o su tabla. Ejecute primero 01-esquema-y-datos.sql.', 1;

DECLARE @clave nvarchar(4000) = N'$(ClaveAplicacion)';

-- Sin el modo SQLCMD la variable no se sustituye, y su nombre, que es público, quedaría como contraseña.
IF @clave = N'$' + N'(ClaveAplicacion)'
    THROW 50003, N'La variable ClaveAplicacion no se sustituyó. Active el modo SQLCMD o use sqlcmd.', 1;

IF LEN(@clave) NOT BETWEEN 12 AND 128
    THROW 50004, N'La contraseña debe tener de 12 a 128 caracteres.', 1;

BEGIN TRANSACTION;

-- CREATE LOGIN no acepta parámetros, así que la orden se arma como texto.
DECLARE @orden nvarchar(max) =
    CASE WHEN SUSER_ID(N'registro_empleados_app') IS NULL THEN N'CREATE' ELSE N'ALTER' END
    + N' LOGIN registro_empleados_app WITH PASSWORD = N''' + REPLACE(@clave, N'''', N'''''')
    + N''', DEFAULT_DATABASE = RegistroEmpleados, CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;';
EXEC sys.sp_executesql @orden;

-- Los permisos del servidor solo se cambian desde master.
EXEC master.sys.sp_executesql N'DENY VIEW ANY DATABASE TO registro_empleados_app;';

-- Se crea de nuevo cada vez: así pierde cualquier permiso que alguien le haya dado de más, y queda unido a su acceso
-- aunque la base se haya restaurado en otro servidor.
IF USER_ID(N'registro_empleados_app') IS NOT NULL
    DROP USER registro_empleados_app;

CREATE USER registro_empleados_app FOR LOGIN registro_empleados_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.Empleados TO registro_empleados_app;

COMMIT TRANSACTION;

IF SERVERPROPERTY(N'IsIntegratedSecurityOnly') = 1
    PRINT N'Aviso: este servidor solo acepta cuentas de Windows. Active el modo mixto para usar registro_empleados_app.';

SELECT permiso.permission_name AS Permiso, permiso.state_desc AS Estado, OBJECT_NAME(permiso.major_id) AS Tabla
FROM sys.database_permissions AS permiso
WHERE permiso.grantee_principal_id = USER_ID(N'registro_empleados_app')
ORDER BY permiso.permission_name;
GO
