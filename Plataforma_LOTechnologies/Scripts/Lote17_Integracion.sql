/* =====================================================================================
   LO Technologies — Lote17_Integracion.sql
   Ejecutar UNA vez en SQL Server Management Studio, sobre BD_LOTechnologies, ANTES de abrir la
   aplicación con el código del lote 17.

   1. Crea las tablas de la integración con el sistema de punto de venta:
        ConteoCirculacion   personas contadas por los sensores (entrada del local o un sector) por hora
        IntegracionEmpresa  clave de integración de cada empresa (solo se guarda el hash, nunca la clave)
        IntegracionLote     datos extra de cada lote recibido por el web service (método, rechazados, errores)
      Las tres tienen dígito verificador horizontal (DVH) y su fila en DigitoVerificador.
      Se usan tablas nuevas en lugar de agregar columnas a Empresa o Importacion, porque una columna
      nueva cambiaría el DVH de todas sus filas.
   2. Amplía la restricción CK_Importacion_Tipo para aceptar lotes de tipo 'Conteo'.
   3. Crea el permiso "Gestionar integración" y se lo agrega al perfil Administrador (si existe).
      El superusuario lo tiene siempre.
   4. Borra de la tabla Traduccion el texto de ayuda que cambió en este lote, para que
      "Idiomas → Sincronizar claves" lo vuelva a crear con el texto nuevo.

   Se puede ejecutar más de una vez: lo que ya existe no se vuelve a crear.
   ===================================================================================== */
USE BD_LOTechnologies;
GO

IF OBJECT_ID(N'dbo.ConteoCirculacion', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ConteoCirculacion (
        CodigoConteo       INT            IDENTITY(1, 1) NOT NULL,
        CodigoLocal        INT            NOT NULL,
        CodigoSector       INT            NULL,      -- NULL = sensor de la entrada del local
        FechaHora          DATETIME       NOT NULL,
        Personas           INT            NOT NULL,
        CodigoImportacion  INT            NULL,
        DVH                NVARCHAR(MAX)  NULL,
        CONSTRAINT PK_ConteoCirculacion PRIMARY KEY (CodigoConteo),
        CONSTRAINT FK_ConteoCirculacion_Local FOREIGN KEY (CodigoLocal) REFERENCES dbo.Local (CodigoLocal),
        CONSTRAINT FK_ConteoCirculacion_Sector FOREIGN KEY (CodigoSector) REFERENCES dbo.Sector (CodigoSector),
        CONSTRAINT FK_ConteoCirculacion_Importacion FOREIGN KEY (CodigoImportacion) REFERENCES dbo.Importacion (CodigoImportacion),
        CONSTRAINT CK_ConteoCirculacion_Personas CHECK (Personas >= 0)
    );
    CREATE INDEX IX_ConteoCirculacion_Local_Fecha ON dbo.ConteoCirculacion (CodigoLocal, FechaHora);
    PRINT 'Tabla ConteoCirculacion creada.';
END
GO

IF OBJECT_ID(N'dbo.IntegracionEmpresa', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.IntegracionEmpresa (
        CodigoEmpresa    INT            NOT NULL,
        ClaveHash        NVARCHAR(200)  NOT NULL,
        FechaGeneracion  DATETIME       NOT NULL,
        DVH              NVARCHAR(MAX)  NULL,
        CONSTRAINT PK_IntegracionEmpresa PRIMARY KEY (CodigoEmpresa),
        CONSTRAINT FK_IntegracionEmpresa_Empresa FOREIGN KEY (CodigoEmpresa) REFERENCES dbo.Empresa (CodigoEmpresa)
    );
    PRINT 'Tabla IntegracionEmpresa creada.';
END
GO

IF OBJECT_ID(N'dbo.IntegracionLote', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.IntegracionLote (
        CodigoImportacion  INT            NOT NULL,
        Metodo             NVARCHAR(30)   NOT NULL,
        Rechazados         INT            NOT NULL,
        Errores            NVARCHAR(MAX)  NULL,
        DVH                NVARCHAR(MAX)  NULL,
        CONSTRAINT PK_IntegracionLote PRIMARY KEY (CodigoImportacion),
        CONSTRAINT FK_IntegracionLote_Importacion FOREIGN KEY (CodigoImportacion) REFERENCES dbo.Importacion (CodigoImportacion)
    );
    PRINT 'Tabla IntegracionLote creada.';
END
GO

-- Importacion.Tipo acepta también 'Conteo' (los lotes de conteos de personas de la integración)
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Importacion_Tipo')
    ALTER TABLE dbo.Importacion DROP CONSTRAINT CK_Importacion_Tipo;
ALTER TABLE dbo.Importacion ADD CONSTRAINT CK_Importacion_Tipo CHECK (Tipo IN (N'Venta', N'Stock', N'Conteo'));
PRINT 'Restricción CK_Importacion_Tipo actualizada (Venta, Stock, Conteo).';
GO

-- Dígito verificador vertical de las tablas nuevas (vacías: DVV vacío y 0 registros)
IF NOT EXISTS (SELECT 1 FROM dbo.DigitoVerificador WHERE NombreTabla = N'ConteoCirculacion')
    INSERT INTO dbo.DigitoVerificador (NombreTabla, DVV, CantidadRegistros) VALUES (N'ConteoCirculacion', N'', 0);
IF NOT EXISTS (SELECT 1 FROM dbo.DigitoVerificador WHERE NombreTabla = N'IntegracionEmpresa')
    INSERT INTO dbo.DigitoVerificador (NombreTabla, DVV, CantidadRegistros) VALUES (N'IntegracionEmpresa', N'', 0);
IF NOT EXISTS (SELECT 1 FROM dbo.DigitoVerificador WHERE NombreTabla = N'IntegracionLote')
    INSERT INTO dbo.DigitoVerificador (NombreTabla, DVV, CantidadRegistros) VALUES (N'IntegracionLote', N'', 0);
GO

-- Permiso nuevo (el nombre tiene que ser igual al de PermisoNombres.GestionarIntegracion en BE/PermisoSimple.cs)
IF NOT EXISTS (SELECT 1 FROM dbo.Permiso WHERE Nombre_Permiso = N'Gestionar integración')
BEGIN
    IF COLUMNPROPERTY(OBJECT_ID(N'dbo.Permiso'), N'Cod_Permiso', 'IsIdentity') = 1
        INSERT INTO dbo.Permiso (Nombre_Permiso) VALUES (N'Gestionar integración');
    ELSE
        INSERT INTO dbo.Permiso (Cod_Permiso, Nombre_Permiso)
        SELECT ISNULL(MAX(Cod_Permiso), 0) + 1, N'Gestionar integración' FROM dbo.Permiso;
    PRINT 'Permiso "Gestionar integración" creado.';
END
GO

-- Se agrega al perfil Administrador (los demás perfiles se arman desde la pantalla Permisos)
DECLARE @CodPermiso INT = (SELECT Cod_Permiso FROM dbo.Permiso WHERE Nombre_Permiso = N'Gestionar integración');
DECLARE @CodPerfil INT = (SELECT TOP 1 Cod_Perfil FROM dbo.Perfil WHERE Nombre_Perfil = N'Administrador');
IF @CodPerfil IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.PermisoPerfil WHERE Cod_Perfil = @CodPerfil AND Cod_Permiso = @CodPermiso)
BEGIN
    INSERT INTO dbo.PermisoPerfil (Cod_Permiso, Cod_Perfil) VALUES (@CodPermiso, @CodPerfil);
    PRINT 'Permiso agregado al perfil Administrador.';
END
GO

-- Texto que cambió en el lote 17 (se vuelve a crear con "Sincronizar claves")
DELETE FROM dbo.Traduccion WHERE Clave IN (N'ayuda.layout.circulacion.pasos');
PRINT CONCAT(@@ROWCOUNT, ' traducciones borradas para sincronizar.');
GO
