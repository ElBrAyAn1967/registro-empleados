/*
  Registro de Empleados · 01 · Esquema y datos de ejemplo
  ───────────────────────────────────────────────────────
  Motor      SQL Server 2019, 2022 o 2025, en cualquier edición.
  Qué hace   Crea la base RegistroEmpleados, la tabla Empleados y cinco empleados de ejemplo.
  Repetible  Se puede ejecutar más de una vez: solo crea lo que falta y nunca borra ni cambia datos existentes.

  SSMS       Abrir este archivo y presionar F5.
  sqlcmd     sqlcmd -S localhost -E -C -b -i 01-esquema-y-datos.sql

  Las personas y los teléfonos son inventados.
*/

SET NOCOUNT ON;

-- La vista indexada de más abajo los necesita. SSMS ya los trae así; sqlcmd, no.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID(N'RegistroEmpleados') IS NULL
    CREATE DATABASE RegistroEmpleados;
GO

USE RegistroEmpleados;
GO

-- Si algo falla se deshace todo: la tabla y sus datos quedan completos, o no quedan.
SET XACT_ABORT ON;

-- Si la base no se pudo crear, el USE anterior no tuvo efecto. Sin esta revisión, la tabla acabaría en master.
IF DB_NAME() <> N'RegistroEmpleados'
    THROW 50001, N'No se pudo entrar a la base RegistroEmpleados. No se creó nada: revise que su usuario pueda crear bases de datos.', 1;

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Empleados', N'U') IS NULL
BEGIN
    /*
      Modelo entidad-relación: una entidad, sin relaciones.

          EMPLEADOS
          ├─ PK  Id             int            lo asigna la base
          ├─     Nombre         nvarchar(120)  dato personal
          ├─     Telefono       nvarchar(20)   dato personal
          ├─     Puesto         nvarchar(80)
          ├─     FechaIngreso   date
          └─ UQ  Nombre                         no se repite; ver NombresUnicos

      Cada regla dice qué SÍ puede entrar; todo lo demás se rechaza y la fila no se guarda. Así quedan fuera, sin tener
      que nombrarlos, etiquetas, punto y coma, comillas dobles, emojis y caracteres invisibles. La aplicación revisa antes
      y explica cada error; estas reglas protegen de cualquier otro programa que escriba aquí.
      BIN2 compara letra por letra. Sin él, el resultado dependería del idioma del servidor, que además ignora algunas
      letras: diez signos medievales (como U+1EFF) no cuentan al comparar nombres, y por eso no se admiten.
      El guion va al principio de cada lista: al final, SQL Server lo lee como un rango y deja pasar otros signos.
    */
    CREATE TABLE dbo.Empleados
    (
        Id           int IDENTITY(1, 1) NOT NULL,
        Nombre       nvarchar(120)      COLLATE Modern_Spanish_100_CI_AI NOT NULL,
        Telefono     nvarchar(20)       NOT NULL,
        Puesto       nvarchar(80)       NOT NULL,
        FechaIngreso date               NOT NULL,

        CONSTRAINT PK_Empleados PRIMARY KEY CLUSTERED (Id),

        -- Empieza con letra. Después, letras con cualquier acento, espacio, punto, guion y apóstrofo (O'Farrill).
        CONSTRAINT CK_Empleados_Nombre_Valido CHECK
        (
                Nombre COLLATE Latin1_General_100_BIN2 LIKE N'[A-Za-zÀ-ÖØ-öø-ɏḀ-ẛẠ-ỹ]%'
            AND Nombre COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^-A-Za-zÀ-ÖØ-öø-ɏḀ-ẛẠ-ỹ .''’]%'
            AND Nombre COLLATE Latin1_General_100_BIN2 NOT LIKE N'%  %'
            AND Nombre COLLATE Latin1_General_100_BIN2 NOT LIKE N'%--%'
            AND Nombre COLLATE Latin1_General_100_BIN2 NOT LIKE N'% '
        ),

        -- Una sola forma de escribirlo, para que todos se lean y se busquen igual: 10 dígitos si es de México,
        -- o + y de 10 a 15 dígitos si es de otro país. La aplicación acepta espacios, guiones y paréntesis, y los quita.
        CONSTRAINT CK_Empleados_Telefono_Valido CHECK
        (
               (LEN(Telefono) = 10 AND Telefono COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9]%')
            OR (LEN(Telefono) BETWEEN 11 AND 16 AND Telefono COLLATE Latin1_General_100_BIN2 LIKE N'+[1-9]%'
                AND SUBSTRING(Telefono, 2, 20) COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9]%'
                AND Telefono COLLATE Latin1_General_100_BIN2 NOT LIKE N'+52%')
        ),

        -- Empieza con letra o número. Admite lo que usan los puestos reales: «Jr.», «C#», «Compras / Almacén», «(turno 2)».
        CONSTRAINT CK_Empleados_Puesto_Valido CHECK
        (
                Puesto COLLATE Latin1_General_100_BIN2 LIKE N'[0-9A-Za-zÀ-ÖØ-öø-ɏḀ-ẛẠ-ỹ]%'
            AND Puesto COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^-0-9A-Za-zÀ-ÖØ-öø-ɏḀ-ẛẠ-ỹ .,/&()+#]%'
            AND Puesto COLLATE Latin1_General_100_BIN2 NOT LIKE N'%  %'
            AND Puesto COLLATE Latin1_General_100_BIN2 NOT LIKE N'%--%'
            AND Puesto COLLATE Latin1_General_100_BIN2 NOT LIKE N'% '
        ),

        -- Hasta un año adelante, para contratos ya firmados.
        CONSTRAINT CK_Empleados_FechaIngreso_Valida CHECK
            (FechaIngreso BETWEEN '19000101' AND DATEADD(YEAR, 1, CONVERT(date, SYSDATETIME())))
    );

    /*
      Un nombre no se repite, aunque cambie el teléfono. Tampoco cuentan las mayúsculas, los acentos, el orden ni los
      signos: «Brian Jovany López Pérez» y «lopez perez brian jovany» son la misma persona. «Pena» y «Peña» no, porque la
      ñ es otra letra. En la tabla, cada nombre se guarda como se escribió.

      El orden no se puede comparar con un UNIQUE normal, y la tabla debe tener solo cinco campos. Por eso hay una vista que
      lee cada nombre con sus palabras ordenadas, y su índice impide que haya dos iguales. SQL Server la revisa en cada
      cambio, así que tampoco se cuelan dos que lleguen en el mismo instante.
    */
    EXEC (N'
    CREATE FUNCTION dbo.NombreSinOrden (@nombre nvarchar(120)) RETURNS nvarchar(120) WITH SCHEMABINDING AS
    BEGIN
        -- NCHAR(39) y NCHAR(8217) son los dos apóstrofos. Todos los signos cuentan como un espacio.
        RETURN
        (
            SELECT STRING_AGG(value, N'' '') WITHIN GROUP (ORDER BY value COLLATE Modern_Spanish_100_CI_AI)
            FROM STRING_SPLIT(TRANSLATE(@nombre, N''-.'' + NCHAR(39) + NCHAR(8217), N''    ''), N'' '')
            WHERE value <> N''''
        );
    END;');

    EXEC (N'
    CREATE VIEW dbo.NombresUnicos WITH SCHEMABINDING AS
    SELECT dbo.NombreSinOrden(Nombre) COLLATE Modern_Spanish_100_CI_AI AS Nombre
    FROM dbo.Empleados;');

    EXEC (N'CREATE UNIQUE CLUSTERED INDEX UQ_Empleados_Nombre ON dbo.NombresUnicos (Nombre);');

    -- Queda anotado dentro de la base qué columnas son datos personales (SSMS: Tareas > Clasificación de datos).
    ADD SENSITIVITY CLASSIFICATION TO dbo.Empleados.Nombre, dbo.Empleados.Telefono
        WITH (LABEL = N'Confidencial', INFORMATION_TYPE = N'Datos personales de contacto', RANK = MEDIUM);

    -- Dentro del mismo IF: los ejemplos entran una sola vez, al crear la tabla. Si después se eliminan, no reaparecen.
    INSERT INTO dbo.Empleados (Nombre, Telefono, Puesto, FechaIngreso)
    VALUES
        (N'Ximena Ordóñez Güemes',    N'5500000101',   N'Coordinadora de Servicio Técnico', '20190204'),
        (N'Íñigo Peña Zúñiga',        N'+34910000102', N'Técnico en Electrónica',           '20210816'),
        (N'Guadalupe Ibáñez Cortés',  N'8100000103',   N'Analista de Soporte',              '20220301'),
        (N'Tomás Arriaga Muñoz',      N'2220000104',   N'Desarrollador Web',                '20240229'),
        (N'Renata Villaseñor Quiroz', N'9990000105',   N'Administradora de Almacén',        '20251117');
END;

COMMIT TRANSACTION;

SELECT Id, Nombre, Telefono, Puesto, FechaIngreso
FROM dbo.Empleados
ORDER BY Id;
GO
