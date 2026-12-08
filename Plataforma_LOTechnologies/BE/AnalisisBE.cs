using System;
using System.Collections.Generic;

namespace BE
{
    /// <summary>
    /// Datos de entrada de un análisis estadístico: un punto por elemento (sector, semana o producto).
    /// X e Y dependen del análisis (por ejemplo, circulación y ventas por m² en la regresión).
    /// </summary>
    public class DatosAnalisis
    {
        public List<PuntoAnalisis> Puntos { get; set; } = new List<PuntoAnalisis>();
        public int SemanasAProyectar { get; set; } // tendencia: semanas de proyección
    }
    public class PuntoAnalisis
    {
        public int Codigo { get; set; }       // código del sector o del producto; número de semana en la tendencia
        public string Etiqueta { get; set; }  // nombre que se muestra
        public decimal X { get; set; }
        public decimal Y { get; set; }
    }

    /// <summary>
    /// Resultado de un análisis: los valores calculados, los pasos del cálculo con los números reales,
    /// una fila por elemento y la serie para el gráfico. El panel "Ver cálculo" lo muestra sin saber de qué análisis viene.
    /// </summary>
    public class ResultadoAnalisis
    {
        public const string REGRESION = "regresion";
        public const string TENDENCIA = "tendencia";
        public const string INDICE = "indice";
        public const string PARETO = "pareto";

        public string Codigo { get; set; }
        public string ClaveTitulo { get; set; }
        public string ClaveExplicacion { get; set; }
        // Con menos datos que el mínimo no se muestra un resultado poco confiable: el panel dice por qué
        public bool DatosSuficientes { get; set; } = true;
        public string ClaveDatosInsuficientes { get; set; }
        public object[] ParametrosInsuficientes { get; set; } = new object[0];
        public Dictionary<string, decimal> Valores { get; set; } = new Dictionary<string, decimal>();
        public List<PasoCalculo> Pasos { get; set; } = new List<PasoCalculo>();
        public List<FilaAnalisis> Filas { get; set; } = new List<FilaAnalisis>();
        public GraficoAnalisis Grafico { get; set; }

        public decimal Valor(string pNombre)
        {
            decimal valor;
            return Valores.TryGetValue(pNombre, out valor) ? valor : 0;
        }
    }
    // Un paso: qué se calcula (clave de traducción), la fórmula y la misma fórmula con los números reales.
    // Sustitucion es un formato con {0}, {1}...: la pantalla pone los Numeros con el formato del idioma elegido.
    public class PasoCalculo
    {
        public string ClaveDescripcion { get; set; }
        public string Formula { get; set; }
        public string Sustitucion { get; set; }
        public decimal[] Numeros { get; set; } = new decimal[0];
    }
    // Una fila de la tabla del panel: un sector, una semana o un producto, con sus valores y cómo quedó clasificado
    public class FilaAnalisis
    {
        public int Codigo { get; set; }
        public string Etiqueta { get; set; }
        public List<decimal?> Valores { get; set; } = new List<decimal?>();
        public string Clasificacion { get; set; } // "arriba" / "abajo" / "normal" / "A" / "B" / "C"...
    }

    public class GraficoAnalisis
    {
        public const string DISPERSION = "dispersion"; // puntos y la recta ajustada
        public const string SERIE = "serie";           // serie en el tiempo, recta y banda de proyección
        public const string BARRAS = "barras";         // barras y curva acumulada (Pareto)
        public string Tipo { get; set; }
        public string ClaveEjeX { get; set; }
        public string ClaveEjeY { get; set; }
        public List<string> ClavesColumnas { get; set; } = new List<string>(); // encabezados de la tabla del panel (después de la etiqueta)
        public List<PuntoGrafico> Puntos { get; set; } = new List<PuntoGrafico>();
        public List<PuntoGrafico> Linea { get; set; } = new List<PuntoGrafico>();       // recta ajustada / curva acumulada
        public List<PuntoGrafico> BandaInferior { get; set; } = new List<PuntoGrafico>();
        public List<PuntoGrafico> BandaSuperior { get; set; } = new List<PuntoGrafico>();
    }
    public class PuntoGrafico
    {
        public decimal X { get; set; }
        public decimal Y { get; set; }
        public string Etiqueta { get; set; }
        public string Clasificacion { get; set; } // para el color: "arriba", "abajo", "normal", "proyeccion"
    }
}
