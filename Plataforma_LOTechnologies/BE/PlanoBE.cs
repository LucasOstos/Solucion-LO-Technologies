using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BE
{
    // Una celda del plano del local. Las celdas vacías no se guardan.
    public class CeldaPlano
    {
        public const string TIPO_SECTOR = "Sector";
        public const string TIPO_PASILLO = "Pasillo";
        public const string TIPO_ENTRADA = "Entrada";
        public const string TIPO_CAJAS = "Cajas";
        public static readonly string[] TIPOS = { TIPO_SECTOR, TIPO_PASILLO, TIPO_ENTRADA, TIPO_CAJAS };

        public int Fila { get; set; }        // 0 = fila de arriba (fondo del local)
        public int Columna { get; set; }     // 0 = columna de la izquierda
        public string Tipo { get; set; }
        public int? CodigoSector { get; set; } // solo si Tipo = Sector
    }

    // Plano de un layout dibujado en la plataforma: una grilla de Filas x Columnas celdas de MetrosPorCelda m² cada una
    public class PlanoLocal
    {
        public const int MINIMO_COLUMNAS = 6;
        public const int MAXIMO_COLUMNAS = 20;
        public const int MINIMO_FILAS = 4;
        public const int MAXIMO_FILAS = 14;
        public const int COLUMNAS_PREDETERMINADAS = 12;
        public const int FILAS_PREDETERMINADAS = 8;
        public const decimal MINIMO_METROS_CELDA = 0.25m;
        public const decimal MAXIMO_METROS_CELDA = 100m;

        public int CodigoLayout { get; set; }
        public int Columnas { get; set; }
        public int Filas { get; set; }
        public decimal MetrosPorCelda { get; set; }
        public List<CeldaPlano> Celdas { get; set; } = new List<CeldaPlano>();

        public CeldaPlano ObtenerCelda(int pFila, int pColumna)
        {
            return Celdas.FirstOrDefault(c => c.Fila == pFila && c.Columna == pColumna);
        }
    }

    // Lo que el sistema calcula de cada sector a partir del plano
    public class MetricaSectorPlano
    {
        public int CodigoSector { get; set; }
        public int CantidadCeldas { get; set; }
        public decimal Superficie { get; set; }          // m²
        public string Ubicacion { get; set; }            // "Frente - Izquierda", etc.
        public int? PasosDesdeEntrada { get; set; }      // celdas de pasillo desde la entrada (null = no se llega)
        public decimal? DistanciaEntrada { get; set; }   // metros aproximados (pasos x lado de la celda)
    }
}
