/* =====================================================================================
   LO Technologies — Lote16b_PlanoEscenario.sql
   Ejecutar UNA vez en SQL Server Management Studio, sobre BD_LOTechnologies, ANTES de abrir la
   aplicación con el código del lote 16b. Requiere haber ejecutado antes Lote16_PlanoLocal.sql.

   1. Crea las tablas del plano propuesto de cada escenario (escenario dibujado sobre el plano vigente):
        EscenarioGrilla  tamaño de la grilla del escenario (columnas, filas, m² por celda)
        EscenarioCelda   cada celda ocupada: sector, pasillo, entrada o cajas
      Las dos tienen dígito verificador horizontal (DVH) y su fila en DigitoVerificador.
      Los escenarios ya creados (con la lista de acciones) no tienen plano y siguen funcionando igual.
   2. Borra de la tabla Traduccion los textos de ayuda que cambiaron en este lote, para que
      "Idiomas → Sincronizar claves" los vuelva a crear con el texto nuevo.

   Se puede ejecutar más de una vez: lo que ya existe no se vuelve a crear.
   ===================================================================================== */
USE BD_LOTechnologies;
GO

IF OBJECT_ID(N'dbo.EscenarioGrilla', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EscenarioGrilla (
        CodigoEscenario INT            NOT NULL,
        Columnas        INT            NOT NULL,
        Filas           INT            NOT NULL,
        MetrosPorCelda  DECIMAL(6, 2)  NOT NULL,
        DVH             NVARCHAR(MAX)  NULL,
        CONSTRAINT PK_EscenarioGrilla PRIMARY KEY (CodigoEscenario),
        CONSTRAINT FK_EscenarioGrilla_Escenario FOREIGN KEY (CodigoEscenario) REFERENCES dbo.Escenario (CodigoEscenario),
        CONSTRAINT CK_EscenarioGrilla_Tamanio CHECK (Columnas BETWEEN 6 AND 20 AND Filas BETWEEN 4 AND 14 AND MetrosPorCelda > 0)
    );
    PRINT 'Tabla EscenarioGrilla creada.';
END
GO

IF OBJECT_ID(N'dbo.EscenarioCelda', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EscenarioCelda (
        CodigoCelda     INT            IDENTITY(1, 1) NOT NULL,
        CodigoEscenario INT            NOT NULL,
        Fila            INT            NOT NULL,
        Columna         INT            NOT NULL,
        Tipo            NVARCHAR(20)   NOT NULL,
        CodigoSector    INT            NULL,
        DVH             NVARCHAR(MAX)  NULL,
        CONSTRAINT PK_EscenarioCelda PRIMARY KEY (CodigoCelda),
        CONSTRAINT FK_EscenarioCelda_EscenarioGrilla FOREIGN KEY (CodigoEscenario) REFERENCES dbo.EscenarioGrilla (CodigoEscenario),
        CONSTRAINT FK_EscenarioCelda_Sector FOREIGN KEY (CodigoSector) REFERENCES dbo.Sector (CodigoSector),
        CONSTRAINT UQ_EscenarioCelda_Posicion UNIQUE (CodigoEscenario, Fila, Columna),
        CONSTRAINT CK_EscenarioCelda_Tipo CHECK (Tipo IN (N'Sector', N'Pasillo', N'Entrada', N'Cajas')),
        CONSTRAINT CK_EscenarioCelda_Sector CHECK ((Tipo = N'Sector' AND CodigoSector IS NOT NULL) OR (Tipo <> N'Sector' AND CodigoSector IS NULL))
    );
    PRINT 'Tabla EscenarioCelda creada.';
END
GO

-- Dígito verificador vertical de las tablas nuevas (vacías: DVV vacío y 0 registros)
IF NOT EXISTS (SELECT 1 FROM dbo.DigitoVerificador WHERE NombreTabla = N'EscenarioGrilla')
    INSERT INTO dbo.DigitoVerificador (NombreTabla, DVV, CantidadRegistros) VALUES (N'EscenarioGrilla', N'', 0);
IF NOT EXISTS (SELECT 1 FROM dbo.DigitoVerificador WHERE NombreTabla = N'EscenarioCelda')
    INSERT INTO dbo.DigitoVerificador (NombreTabla, DVV, CantidadRegistros) VALUES (N'EscenarioCelda', N'', 0);
GO

-- Textos que cambiaron en el lote 16b (se vuelven a crear con "Sincronizar claves")
DELETE FROM dbo.Traduccion
WHERE Clave IN (
    N'ayuda.escenarios.crear.pasos',
    N'ayuda.escenarios.crear.consejo',
    N'ayuda.escenarios.errores.pasos'
);
PRINT CONCAT(@@ROWCOUNT, ' traducciones borradas para sincronizar.');
GO
