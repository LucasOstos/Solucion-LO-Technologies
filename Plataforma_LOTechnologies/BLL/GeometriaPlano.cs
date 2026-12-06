using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BE;

namespace BLL
{
    /// <summary>
    /// Cálculos sobre el plano dibujado del local: superficie, ubicación y distancia a la entrada de cada sector,
    /// y la conversión del plano a texto (para pasarlo entre el editor de la pantalla y el servidor).
    /// Son funciones puras: no leen ni escriben la base.
    /// </summary>
    public static class GeometriaPlano
    {
        private static readonly string[] FILAS_UBICACION = { "Fondo", "Centro", "Frente" };      // de arriba hacia abajo
        private static readonly string[] COLUMNAS_UBICACION = { "Izquierda", "Centro", "Derecha" };
        private static readonly int[] DF = { -1, 1, 0, 0 };
        private static readonly int[] DC = { 0, 0, -1, 1 };

        #region Métricas por sector
        public static Dictionary<int, MetricaSectorPlano> CalcularMetricas(PlanoLocal pPlano)
        {
            int?[,] pasos = CalcularPasosDesdeEntrada(pPlano);
            decimal lado = (decimal)Math.Sqrt((double)pPlano.MetrosPorCelda);
            var metricas = new Dictionary<int, MetricaSectorPlano>();
            foreach (var grupo in pPlano.Celdas.Where(c => c.Tipo == CeldaPlano.TIPO_SECTOR && c.CodigoSector != null).GroupBy(c => c.CodigoSector.Value))
            {
                List<CeldaPlano> celdas = grupo.ToList();
                int? minimo = null;
                foreach (CeldaPlano celda in celdas)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int f = celda.Fila + DF[d], c = celda.Columna + DC[d];
                        if (f < 0 || c < 0 || f >= pPlano.Filas || c >= pPlano.Columnas || pasos[f, c] == null) continue;
                        int candidato = pasos[f, c].Value + 1;
                        if (minimo == null || candidato < minimo) minimo = candidato;
                    }
                }
                metricas[grupo.Key] = new MetricaSectorPlano
                {
                    CodigoSector = grupo.Key,
                    CantidadCeldas = celdas.Count,
                    Superficie = Math.Round(celdas.Count * pPlano.MetrosPorCelda, 2),
                    Ubicacion = CalcularUbicacion(pPlano, celdas),
                    PasosDesdeEntrada = minimo,
                    DistanciaEntrada = minimo == null ? (decimal?)null : Math.Round(minimo.Value * lado, 1)
                };
            }
            return metricas;
        }
        // Zona de 3 x 3 según el centro del sector: abajo = frente (donde suele estar la entrada), arriba = fondo
        public static string CalcularUbicacion(PlanoLocal pPlano, List<CeldaPlano> pCeldas)
        {
            double filaMedia = pCeldas.Average(c => c.Fila + 0.5) / pPlano.Filas;
            double columnaMedia = pCeldas.Average(c => c.Columna + 0.5) / pPlano.Columnas;
            int zonaFila = Math.Min(2, (int)(filaMedia * 3));
            int zonaColumna = Math.Min(2, (int)(columnaMedia * 3));
            return FILAS_UBICACION[zonaFila] + " - " + COLUMNAS_UBICACION[zonaColumna];
        }
        // Recorrido a lo ancho desde todas las entradas, caminando solo por pasillos y entradas.
        // El resultado de cada celda transitable es la cantidad de pasos desde la entrada más cercana (0 = la entrada).
        public static int?[,] CalcularPasosDesdeEntrada(PlanoLocal pPlano)
        {
            var pasos = new int?[pPlano.Filas, pPlano.Columnas];
            var transitable = new bool[pPlano.Filas, pPlano.Columnas];
            var cola = new Queue<CeldaPlano>();
            foreach (CeldaPlano celda in pPlano.Celdas)
            {
                if (celda.Fila >= pPlano.Filas || celda.Columna >= pPlano.Columnas) continue;
                if (celda.Tipo == CeldaPlano.TIPO_PASILLO || celda.Tipo == CeldaPlano.TIPO_ENTRADA) transitable[celda.Fila, celda.Columna] = true;
                if (celda.Tipo == CeldaPlano.TIPO_ENTRADA)
                {
                    pasos[celda.Fila, celda.Columna] = 0;
                    cola.Enqueue(celda);
                }
            }
            while (cola.Count > 0)
            {
                CeldaPlano actual = cola.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int f = actual.Fila + DF[d], c = actual.Columna + DC[d];
                    if (f < 0 || c < 0 || f >= pPlano.Filas || c >= pPlano.Columnas || !transitable[f, c] || pasos[f, c] != null) continue;
                    pasos[f, c] = pasos[actual.Fila, actual.Columna] + 1;
                    cola.Enqueue(new CeldaPlano { Fila = f, Columna = c });
                }
            }
            return pasos;
        }
        #endregion

        #region Comparar el plano propuesto de un escenario con el vigente
        public const string ACCION_MOVER_FRENTE = "Mover al frente";
        public const string ACCION_MOVER_FONDO = "Mover al fondo";
        public const string ACCION_AMPLIAR = "Ampliar superficie";
        public const string ACCION_REDUCIR = "Reducir superficie";

        // Cambios de cada sector entre los dos planos:
        //   más celdas = Ampliar superficie, menos celdas = Reducir superficie,
        //   más cerca de la entrada (menos pasos) = Mover al frente, más lejos = Mover al fondo.
        // Un sector puede tener dos cambios (por ejemplo, moverse y agrandarse). Los sectores que estaban en el vigente
        // y no aparecen en el propuesto se devuelven en pQuitados.
        public static List<KeyValuePair<int, string>> CompararPlanos(PlanoLocal pVigente, PlanoLocal pPropuesto, out List<int> pQuitados)
        {
            Dictionary<int, MetricaSectorPlano> antes = CalcularMetricas(pVigente);
            Dictionary<int, MetricaSectorPlano> despues = CalcularMetricas(pPropuesto);
            pQuitados = antes.Keys.Where(c => !despues.ContainsKey(c)).OrderBy(c => c).ToList();
            var cambios = new List<KeyValuePair<int, string>>();
            foreach (MetricaSectorPlano nuevo in despues.Values.OrderBy(m => m.CodigoSector))
            {
                MetricaSectorPlano anterior;
                antes.TryGetValue(nuevo.CodigoSector, out anterior);
                int celdasAntes = anterior?.CantidadCeldas ?? 0;
                if (nuevo.CantidadCeldas > celdasAntes) cambios.Add(new KeyValuePair<int, string>(nuevo.CodigoSector, ACCION_AMPLIAR));
                else if (nuevo.CantidadCeldas < celdasAntes) cambios.Add(new KeyValuePair<int, string>(nuevo.CodigoSector, ACCION_REDUCIR));
                if (anterior?.PasosDesdeEntrada != null && nuevo.PasosDesdeEntrada != null)
                {
                    if (nuevo.PasosDesdeEntrada < anterior.PasosDesdeEntrada) cambios.Add(new KeyValuePair<int, string>(nuevo.CodigoSector, ACCION_MOVER_FRENTE));
                    else if (nuevo.PasosDesdeEntrada > anterior.PasosDesdeEntrada) cambios.Add(new KeyValuePair<int, string>(nuevo.CodigoSector, ACCION_MOVER_FONDO));
                }
            }
            return cambios;
        }
        #endregion

        #region Plano sugerido
        // Grilla de 12 x 8 armada con la zona de 3 x 3 de cada sector ("Frente - Izquierda", etc.):
        //   columnas 0-2 izquierda, 3 pasillo, 4-7 centro, 8 pasillo, 9-11 derecha
        //   filas 0-1 fondo, 2 pasillo, 3-4 centro, 5 pasillo, 6 frente, 7 cajas / entrada / pasillo
        // Los pasillos verticales conectan la entrada con todos los pasillos, así todos los sectores tienen acceso.
        // Los sectores de una misma zona se reparten sus columnas; si hay más sectores que columnas, los que sobran quedan sin dibujar.
        public static PlanoLocal ArmarPlanoSugerido(decimal pMetrosPorCelda, List<KeyValuePair<int, string>> pSectoresYUbicacion)
        {
            var plano = new PlanoLocal { Columnas = PlanoLocal.COLUMNAS_PREDETERMINADAS, Filas = PlanoLocal.FILAS_PREDETERMINADAS, MetrosPorCelda = pMetrosPorCelda };
            var filasPorZona = new Dictionary<string, int[]> { { "Fondo", new[] { 0, 1 } }, { "Centro", new[] { 3, 4 } }, { "Frente", new[] { 6 } } };
            var columnasPorZona = new Dictionary<string, int[]> { { "Izquierda", new[] { 0, 1, 2 } }, { "Centro", new[] { 4, 5, 6, 7 } }, { "Derecha", new[] { 9, 10, 11 } } };
            int[] filasPasillo = { 2, 5 }, columnasPasillo = { 3, 8 };
            for (int f = 0; f < plano.Filas; f++)
            {
                for (int c = 0; c < plano.Columnas; c++)
                {
                    string tipo = null;
                    if (f == plano.Filas - 1) tipo = c <= 2 ? CeldaPlano.TIPO_CAJAS : (c == 5 || c == 6) ? CeldaPlano.TIPO_ENTRADA : CeldaPlano.TIPO_PASILLO;
                    else if (filasPasillo.Contains(f) || columnasPasillo.Contains(c)) tipo = CeldaPlano.TIPO_PASILLO;
                    if (tipo != null) plano.Celdas.Add(new CeldaPlano { Fila = f, Columna = c, Tipo = tipo });
                }
            }
            foreach (var zona in pSectoresYUbicacion.GroupBy(s => s.Value ?? ""))
            {
                string[] partes = zona.Key.Split(new[] { " - " }, StringSplitOptions.None);
                int[] filasZona, columnasZona;
                if (partes.Length != 2 || !filasPorZona.TryGetValue(partes[0], out filasZona) || !columnasPorZona.TryGetValue(partes[1], out columnasZona)) continue;
                List<int> enZona = zona.Select(s => s.Key).Take(columnasZona.Length).ToList();
                for (int i = 0; i < columnasZona.Length; i++)
                {
                    int codigoSector = enZona[i * enZona.Count / columnasZona.Length];
                    foreach (int f in filasZona)
                    {
                        plano.Celdas.Add(new CeldaPlano { Fila = f, Columna = columnasZona[i], Tipo = CeldaPlano.TIPO_SECTOR, CodigoSector = codigoSector });
                    }
                }
            }
            return plano;
        }
        #endregion

        #region Texto del plano (editor <-> servidor)
        // Formato: "columnas|filas|m2|c1,c2,c3,..." con una celda por posición, fila por fila de arriba hacia abajo.
        // Cada celda: vacía, P (pasillo), E (entrada), C (cajas) o S{código de sector}. Ej: "12|8|4.5|,,P,S14,..."
        public static string Serializar(PlanoLocal pPlano)
        {
            var celdas = new string[pPlano.Filas * pPlano.Columnas];
            foreach (CeldaPlano celda in pPlano.Celdas)
            {
                if (celda.Fila >= pPlano.Filas || celda.Columna >= pPlano.Columnas) continue;
                celdas[celda.Fila * pPlano.Columnas + celda.Columna] = CodigoCelda(celda);
            }
            return pPlano.Columnas + "|" + pPlano.Filas + "|" + pPlano.MetrosPorCelda.ToString("0.##", CultureInfo.InvariantCulture) + "|"
                   + string.Join(",", celdas.Select(c => c ?? ""));
        }
        // Devuelve null si el texto no tiene el formato esperado o el tamaño está fuera de los límites
        public static PlanoLocal Leer(string pTexto)
        {
            if (string.IsNullOrWhiteSpace(pTexto)) return null;
            string[] partes = pTexto.Split('|');
            int columnas, filas;
            decimal metros;
            if (partes.Length != 4 || !int.TryParse(partes[0], out columnas) || !int.TryParse(partes[1], out filas)
                || !decimal.TryParse(partes[2], NumberStyles.Number, CultureInfo.InvariantCulture, out metros)) return null;
            if (columnas < PlanoLocal.MINIMO_COLUMNAS || columnas > PlanoLocal.MAXIMO_COLUMNAS || filas < PlanoLocal.MINIMO_FILAS || filas > PlanoLocal.MAXIMO_FILAS) return null;
            if (metros < PlanoLocal.MINIMO_METROS_CELDA || metros > PlanoLocal.MAXIMO_METROS_CELDA) return null;
            string[] celdas = partes[3].Split(',');
            if (celdas.Length != columnas * filas) return null;
            var plano = new PlanoLocal { Columnas = columnas, Filas = filas, MetrosPorCelda = metros };
            for (int i = 0; i < celdas.Length; i++)
            {
                string codigo = celdas[i].Trim();
                if (codigo == "") continue;
                var celda = new CeldaPlano { Fila = i / columnas, Columna = i % columnas };
                int codigoSector;
                if (codigo == "P") celda.Tipo = CeldaPlano.TIPO_PASILLO;
                else if (codigo == "E") celda.Tipo = CeldaPlano.TIPO_ENTRADA;
                else if (codigo == "C") celda.Tipo = CeldaPlano.TIPO_CAJAS;
                else if (codigo.StartsWith("S") && int.TryParse(codigo.Substring(1), out codigoSector))
                {
                    celda.Tipo = CeldaPlano.TIPO_SECTOR;
                    celda.CodigoSector = codigoSector;
                }
                else return null;
                plano.Celdas.Add(celda);
            }
            return plano;
        }
        private static string CodigoCelda(CeldaPlano pCelda)
        {
            switch (pCelda.Tipo)
            {
                case CeldaPlano.TIPO_PASILLO: return "P";
                case CeldaPlano.TIPO_ENTRADA: return "E";
                case CeldaPlano.TIPO_CAJAS: return "C";
                case CeldaPlano.TIPO_SECTOR: return "S" + pCelda.CodigoSector;
                default: return "";
            }
        }
        #endregion
    }
}
