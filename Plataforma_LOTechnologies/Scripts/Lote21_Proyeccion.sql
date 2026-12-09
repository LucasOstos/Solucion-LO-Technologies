/* =====================================================================================
   LO Technologies — Lote21_Proyeccion.sql
   Ejecutar UNA vez en SQL Server Management Studio, sobre BD_LOTechnologies.
   Borra de Traduccion el texto que cambió (calculo.paso.sinRectaDistancia) para que
   "Idiomas → Sincronizar claves" lo vuelva a crear con el texto nuevo. Se puede ejecutar más de una vez.
   ===================================================================================== */
USE BD_LOTechnologies;
GO

DELETE FROM dbo.Traduccion
WHERE Clave IN (N'calculo.paso.sinRectaDistancia');
PRINT CONCAT(@@ROWCOUNT, ' traducciones borradas para sincronizar.');
GO
