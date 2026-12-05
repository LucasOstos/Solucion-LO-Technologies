using System;
using System.Collections.Generic;

namespace SERVICIO.Logica
{
    /// <summary>
    /// Patrón Strategy — rol: ESTRATEGIA (interfaz).
    /// Lee un archivo de datos (ventas o stock) y lo devuelve como filas de texto: la primera fila es el encabezado
    /// con los nombres de las columnas y las demás son los datos. Así el resto de la importación no depende del formato.
    /// Estrategias concretas: LectorCsv, LectorExcel, LectorXml. Contexto: ImportacionBLL, que elige la estrategia
    /// según la extensión del archivo.
    /// </summary>
    #region Strategy — Estrategia
    public interface ILectorDatos
    {
        // Extensión que lee esta estrategia, en minúsculas y con punto (".csv")
        string Extension { get; }

        // pTipo: tipo de dato que se espera (ImportacionBE.TIPO_VENTA o TIPO_STOCK). Los formatos con estructura
        // propia (XML) lo usan para validar el archivo contra su esquema; los tabulares (CSV, Excel) no lo necesitan.
        // Lanza ExcepcionTraducible si el archivo no se puede leer.
        List<string[]> Leer(byte[] pContenido, string pTipo);
    }
    #endregion
}
