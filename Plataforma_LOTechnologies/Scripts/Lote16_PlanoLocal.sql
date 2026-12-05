/* =====================================================================================
   LO Technologies — Lote16_PlanoLocal.sql
   Ejecutar UNA vez en SQL Server Management Studio, sobre BD_LOTechnologies, ANTES de abrir la
   aplicación con el código del lote 16.

   1. Crea las tablas del plano dibujado del local:
        LayoutGrilla  tamaño de la grilla de cada layout (columnas, filas, m² por celda)
        LayoutCelda   cada celda ocupada: sector, pasillo, entrada o cajas
      Las dos tienen dígito verificador horizontal (DVH) y su fila en DigitoVerificador.
   2. Borra de la tabla Traduccion los textos que cambiaron en este lote, para que
      "Idiomas → Sincronizar claves" los vuelva a crear con el texto nuevo.

   Se puede ejecutar más de una vez: lo que ya existe no se vuelve a crear.
   ===================================================================================== */
USE BD_LOTechnologies;
GO

IF OBJECT_ID(N'dbo.LayoutGrilla', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LayoutGrilla (
        CodigoLayout    INT            NOT NULL,
        Columnas        INT            NOT NULL,
        Filas           INT            NOT NULL,
        MetrosPorCelda  DECIMAL(6, 2)  NOT NULL,
        DVH             NVARCHAR(MAX)  NULL,
        CONSTRAINT PK_LayoutGrilla PRIMARY KEY (CodigoLayout),
        CONSTRAINT FK_LayoutGrilla_Layout FOREIGN KEY (CodigoLayout) REFERENCES dbo.Layout (CodigoLayout),
        CONSTRAINT CK_LayoutGrilla_Tamanio CHECK (Columnas BETWEEN 6 AND 20 AND Filas BETWEEN 4 AND 14 AND MetrosPorCelda > 0)
    );
    PRINT 'Tabla LayoutGrilla creada.';
END
GO

IF OBJECT_ID(N'dbo.LayoutCelda', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LayoutCelda (
        CodigoCelda   INT            IDENTITY(1, 1) NOT NULL,
        CodigoLayout  INT            NOT NULL,
        Fila          INT            NOT NULL,
        Columna       INT            NOT NULL,
        Tipo          NVARCHAR(20)   NOT NULL,
        CodigoSector  INT            NULL,
        DVH           NVARCHAR(MAX)  NULL,
        CONSTRAINT PK_LayoutCelda PRIMARY KEY (CodigoCelda),
        CONSTRAINT FK_LayoutCelda_LayoutGrilla FOREIGN KEY (CodigoLayout) REFERENCES dbo.LayoutGrilla (CodigoLayout),
        CONSTRAINT FK_LayoutCelda_Sector FOREIGN KEY (CodigoSector) REFERENCES dbo.Sector (CodigoSector),
        CONSTRAINT UQ_LayoutCelda_Posicion UNIQUE (CodigoLayout, Fila, Columna),
        CONSTRAINT CK_LayoutCelda_Tipo CHECK (Tipo IN (N'Sector', N'Pasillo', N'Entrada', N'Cajas')),
        CONSTRAINT CK_LayoutCelda_Sector CHECK ((Tipo = N'Sector' AND CodigoSector IS NOT NULL) OR (Tipo <> N'Sector' AND CodigoSector IS NULL))
    );
    PRINT 'Tabla LayoutCelda creada.';
END
GO

-- Dígito verificador vertical de las tablas nuevas (vacías: DVV vacío y 0 registros)
IF NOT EXISTS (SELECT 1 FROM dbo.DigitoVerificador WHERE NombreTabla = N'LayoutGrilla')
    INSERT INTO dbo.DigitoVerificador (NombreTabla, DVV, CantidadRegistros) VALUES (N'LayoutGrilla', N'', 0);
IF NOT EXISTS (SELECT 1 FROM dbo.DigitoVerificador WHERE NombreTabla = N'LayoutCelda')
    INSERT INTO dbo.DigitoVerificador (NombreTabla, DVV, CantidadRegistros) VALUES (N'LayoutCelda', N'', 0);
GO

-- Textos que cambiaron en el lote 16 (se vuelven a crear con "Sincronizar claves")
DELETE FROM dbo.Traduccion
WHERE Clave IN (
    N'mapa.ayuda',
    N'ayuda.layout.cargar.titulo',
    N'ayuda.layout.cargar.cuerpo',
    N'ayuda.layout.cargar.pasos',
    N'ayuda.layout.cargar.consejo',
    N'ayuda.layout.vigente.pasos',
    N'ayuda.layout.sectores.pasos',
    N'ayuda.layout.circulacion.pasos',
    N'ayuda.layout.errores.titulo',
    N'ayuda.layout.errores.cuerpo',
    N'ayuda.layout.errores.pasos'
);
PRINT CONCAT(@@ROWCOUNT, ' traducciones borradas para sincronizar.');
GO
