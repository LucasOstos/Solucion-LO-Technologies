/* =====================================================================================
   LO Technologies — Configurar_IIS_SQL.sql
   Permisos de SQL Server para el sitio publicado en IIS (backup y restore).

   Por qué hace falta:
   En IIS la aplicación se conecta a SQL Server con la identidad del grupo de aplicaciones
   (la cadena de conexión usa Integrated Security). Esa identidad es un login de Windows
   llamado "IIS APPPOOL\<nombre del grupo>". Para hacer un RESTORE hay que poner la base en
   modo de un solo usuario y reemplazarla, y eso solo lo puede hacer un miembro del rol
   sysadmin. Sin este permiso el restore falla con "permiso denegado" (se ve en la bitácora).

   Cómo usarlo:
   1. En el Administrador de IIS, en "Grupos de aplicaciones", fijate el nombre del grupo
      que usa el sitio (por ejemplo LOTechnologies o DefaultAppPool).
   2. Abrí este script en SQL Server Management Studio, conectado con un usuario administrador.
   3. Reemplazá el valor de @Grupo por ese nombre y ejecutá todo el script (F5).
   ===================================================================================== */
USE master;
GO

DECLARE @Grupo sysname = N'DefaultAppPool';   -- <<< nombre del grupo de aplicaciones de IIS
DECLARE @Login sysname = N'IIS APPPOOL\' + @Grupo;
DECLARE @Sql nvarchar(400);

-- 1. Crear el login de Windows del grupo de aplicaciones, si todavía no existe
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = @Login)
BEGIN
    SET @Sql = N'CREATE LOGIN ' + QUOTENAME(@Login) + N' FROM WINDOWS;';
    EXEC (@Sql);
    PRINT 'Login creado: ' + @Login;
END
ELSE
    PRINT 'El login ya existía: ' + @Login;

-- 2. Agregarlo al rol sysadmin (necesario para RESTORE y para ALTER DATABASE ... SINGLE_USER)
IF IS_SRVROLEMEMBER('sysadmin', @Login) = 1
    PRINT 'El login ya era sysadmin.';
ELSE
BEGIN
    SET @Sql = N'ALTER SERVER ROLE [sysadmin] ADD MEMBER ' + QUOTENAME(@Login) + N';';
    EXEC (@Sql);
    PRINT 'Login agregado al rol sysadmin.';
END

-- 3. Verificación: EsSysadmin tiene que dar 1
SELECT name AS LoginGrupoIIS, type_desc AS Tipo, IS_SRVROLEMEMBER('sysadmin', name) AS EsSysadmin
FROM sys.server_principals
WHERE name = @Login;
GO
