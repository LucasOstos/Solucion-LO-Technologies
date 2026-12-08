/* =====================================================================================
   LO Technologies — Lote18c_Ajustes.sql
   Ejecutar UNA vez en SQL Server Management Studio, sobre BD_LOTechnologies, ANTES de abrir la
   aplicación con el código del lote 18c. No crea tablas ni columnas.

   Borra de la tabla Traduccion los textos que cambiaron en este lote (la proyección de escenarios
   pasa a ser proporcional a la circulación), para que "Idiomas → Sincronizar claves" los vuelva a
   crear con el texto nuevo.

   Se puede ejecutar más de una vez.
   ===================================================================================== */
USE BD_LOTechnologies;
GO

DELETE FROM dbo.Traduccion
WHERE Clave IN (
    N'calculo.proyeccion.explicacion',
    N'calculo.paso.nuevasVentasM2',
    N'calculo.paso.nuevasVentas',
    N'escenarios.ayudaSupuestos',
    N'ayuda.escenarios.supuestos.cuerpo',
    N'ayuda.escenarios.supuestos.pasos'
);
PRINT CONCAT(@@ROWCOUNT, ' traducciones borradas para sincronizar.');
GO
