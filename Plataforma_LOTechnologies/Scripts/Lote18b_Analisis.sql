/* =====================================================================================
   LO Technologies — Lote18b_Analisis.sql
   Ejecutar UNA vez en SQL Server Management Studio, sobre BD_LOTechnologies, ANTES de abrir la
   aplicación con el código del lote 18b. No crea tablas ni columnas: la curva ABC y la proyección
   de los escenarios se calculan al pedirlas.

   Borra de la tabla Traduccion los textos que cambiaron en este lote, para que
   "Idiomas → Sincronizar claves" los vuelva a crear con el texto nuevo.

   Se puede ejecutar más de una vez.
   ===================================================================================== */
USE BD_LOTechnologies;
GO

DELETE FROM dbo.Traduccion
WHERE Clave IN (
    N'analisis.motivoQuiebre',
    N'analisis.motivoCoberturaExcesiva',
    N'analisis.motivoEstrella',
    N'analisis.motivoEstrellaFrente',
    N'analisis.motivoLugarPrivilegiado',
    N'analisis.ayudaEstrella',
    N'analisis.ayudaLugar',
    N'analisis.ayudaQuiebre',
    N'analisis.ayudaCoberturaExcesiva',
    N'ayuda.analisis.tipos.pasos',
    N'ayuda.analisis.analizar.cuerpo',
    N'escenarios.supuestos',
    N'escenarios.ayudaSupuestos',
    N'ayuda.escenarios.supuestos.titulo',
    N'ayuda.escenarios.supuestos.cuerpo',
    N'ayuda.escenarios.supuestos.pasos',
    N'calculo.tendencia.explicacion'
);
PRINT CONCAT(@@ROWCOUNT, ' traducciones borradas para sincronizar.');
GO
