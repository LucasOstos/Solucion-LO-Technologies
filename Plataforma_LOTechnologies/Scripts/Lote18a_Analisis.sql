/* =====================================================================================
   LO Technologies — Lote18a_Analisis.sql
   Ejecutar UNA vez en SQL Server Management Studio, sobre BD_LOTechnologies, ANTES de abrir la
   aplicación con el código del lote 18a. No crea tablas: los análisis se calculan al pedirlos.

   1. Borra los índices globales guardados con la escala vieja (0 a 100 puntos). Desde este lote el
      índice es un puntaje z (desvíos respecto del promedio del local) y no se puede comparar con
      los valores anteriores. El del mes en curso se vuelve a guardar solo al abrir Indicadores.
   2. Borra de la tabla Traduccion los textos que cambiaron en este lote, para que
      "Idiomas → Sincronizar claves" los vuelva a crear con el texto nuevo.

   Se puede ejecutar más de una vez.
   ===================================================================================== */
USE BD_LOTechnologies;
GO

DELETE FROM dbo.Indicador WHERE TipoIndicador = N'Índice Global';
PRINT CONCAT(@@ROWCOUNT, ' índices globales de la escala anterior borrados.');
GO

DELETE FROM dbo.Traduccion
WHERE Clave IN (
    N'indicadores.ayudaIndice',
    N'ayuda.indicadores.leer.cuerpo',
    N'ayuda.indicadores.leer.pasos',
    N'ayuda.indicadores.recomendaciones.cuerpo',
    N'ayuda.escenarios.variaciones.pasos',
    N'comparacion.conclusionDetalle',
    N'pdf.puntosVsBase'
);
PRINT CONCAT(@@ROWCOUNT, ' traducciones borradas para sincronizar.');
GO
