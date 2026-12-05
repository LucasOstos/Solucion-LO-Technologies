using System;
using System.Collections.Generic;

/// <summary>
/// Patrón Strategy — rol: ESTRATEGIA (interfaz).
/// Define cómo se pide un gráfico, sin decir con qué herramienta se dibuja.
/// Estrategia concreta: GraficosMsChart. Contexto: ConstructorReportePdf, que la recibe en su constructor.
/// </summary>
#region Strategy — Estrategia
public interface IGeneradorGraficos
{
    // Barras simples (verticales u horizontales). pDestacado = índice de la barra a resaltar (-1 = ninguna). Devuelve una imagen PNG.
    byte[] Barras(List<string> pEtiquetas, List<double> pValores, int pDestacado, bool pHorizontal, int pAncho, int pAlto);
    // Barras agrupadas de dos series (escenario base contra propuesto). Devuelve una imagen PNG.
    byte[] Comparacion(List<string> pEtiquetas, List<double> pBase, List<double> pPropuesto, string pNombreBase, string pNombrePropuesto, int pAncho, int pAlto);
}
#endregion
