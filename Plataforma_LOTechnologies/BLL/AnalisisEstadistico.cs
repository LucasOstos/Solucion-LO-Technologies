using System;
using System.Collections.Generic;
using System.Linq;
using BE;

namespace BLL
{
    /// <summary>
    /// Patrón Strategy — rol: ESTRATEGIA. Un análisis estadístico sobre los datos del propio local.
    /// Contexto: IndicadorBLL (elige el análisis y le pasa los datos). Estrategias concretas: AnalisisRegresion,
    /// AnalisisTendencia (y AnalisisPareto en el lote 18b). El panel "Ver cálculo" muestra cualquier ResultadoAnalisis
    /// sin saber de qué análisis viene.
    /// </summary>
    public interface IAnalisisEstadistico
    {
        ResultadoAnalisis Calcular(DatosAnalisis pDatos);
    }

    /// <summary>
    /// Cuentas comunes: recta de mínimos cuadrados y medidas de dispersión.
    /// Los cortes que se usan (±1 desvío para destacar un residuo, ±0,5 para el índice, |t| ≥ 2 para una tendencia)
    /// son convenciones estadísticas, no números elegidos a mano.
    /// </summary>
    public static class Estadistica
    {
        public const decimal CORTE_RESIDUO = 1m;  // residuo estandarizado destacado
        public const decimal CORTE_T = 2m;        // pendiente distinta de cero (aprox. 95 % de confianza)

        public class Recta
        {
            public int N;
            public decimal MediaX, MediaY, Sxy, Sxx, Syy, B, A, Sse, R2, ErrorEstandar, ErrorPendiente, T;
            public decimal Estimar(decimal pX) { return A + B * pX; }
        }
        // Mínimos cuadrados: b = Sxy ÷ Sxx, a = ȳ − b·x̄, R² = 1 − SSE ÷ Syy, s = √(SSE ÷ (n − 2)), t = b ÷ (s ÷ √Sxx)
        public static Recta AjustarRecta(IList<PuntoAnalisis> pPuntos)
        {
            var r = new Recta { N = pPuntos.Count };
            r.MediaX = pPuntos.Average(p => p.X);
            r.MediaY = pPuntos.Average(p => p.Y);
            foreach (PuntoAnalisis p in pPuntos)
            {
                r.Sxy += (p.X - r.MediaX) * (p.Y - r.MediaY);
                r.Sxx += (p.X - r.MediaX) * (p.X - r.MediaX);
                r.Syy += (p.Y - r.MediaY) * (p.Y - r.MediaY);
            }
            r.B = r.Sxx == 0 ? 0 : r.Sxy / r.Sxx;
            r.A = r.MediaY - r.B * r.MediaX;
            foreach (PuntoAnalisis p in pPuntos)
            {
                decimal residuo = p.Y - r.Estimar(p.X);
                r.Sse += residuo * residuo;
            }
            r.R2 = r.Syy == 0 ? 0 : 1 - r.Sse / r.Syy;
            r.ErrorEstandar = r.N > 2 ? Raiz(r.Sse / (r.N - 2)) : 0;
            r.ErrorPendiente = r.Sxx > 0 ? r.ErrorEstandar / Raiz(r.Sxx) : 0;
            r.T = r.ErrorPendiente > 0 ? r.B / r.ErrorPendiente : 0;
            return r;
        }
        public static decimal Media(IEnumerable<decimal> pValores)
        {
            var lista = pValores.ToList();
            return lista.Count == 0 ? 0 : lista.Average();
        }
        // Desvío estándar muestral (n − 1)
        public static decimal Desvio(IEnumerable<decimal> pValores)
        {
            var lista = pValores.ToList();
            if (lista.Count < 2) return 0;
            decimal media = lista.Average();
            return Raiz(lista.Sum(v => (v - media) * (v - media)) / (lista.Count - 1));
        }
        public static decimal Raiz(decimal pValor)
        {
            return pValor <= 0 ? 0 : (decimal)Math.Sqrt((double)pValor);
        }
        public static decimal R(decimal pValor, int pDecimales = 2)
        {
            return Math.Round(pValor, pDecimales, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// Estrategia concreta: regresión lineal de las ventas por m² (y) contra la circulación (x), un punto por sector.
    /// El residuo dice si el sector vende más o menos de lo que se espera para el tránsito que tiene.
    /// </summary>
    public class AnalisisRegresion : IAnalisisEstadistico
    {
        public const int MINIMO_SECTORES = 3;

        public ResultadoAnalisis Calcular(DatosAnalisis pDatos)
        {
            var resultado = new ResultadoAnalisis
            {
                Codigo = ResultadoAnalisis.REGRESION,
                ClaveTitulo = "calculo.regresion.titulo",
                ClaveExplicacion = "calculo.regresion.explicacion"
            };
            List<PuntoAnalisis> puntos = pDatos.Puntos;
            if (puntos.Count < MINIMO_SECTORES)
            {
                resultado.DatosSuficientes = false;
                resultado.ClaveDatosInsuficientes = "calculo.regresion.pocosSectores";
                resultado.ParametrosInsuficientes = new object[] { MINIMO_SECTORES, puntos.Count };
                return resultado;
            }
            Estadistica.Recta recta = Estadistica.AjustarRecta(puntos);
            if (recta.Sxx == 0)
            {
                resultado.DatosSuficientes = false;
                resultado.ClaveDatosInsuficientes = "calculo.regresion.mismaCirculacion";
                return resultado;
            }
            decimal sumaX = puntos.Sum(p => p.X), sumaY = puntos.Sum(p => p.Y);
            resultado.Valores["n"] = recta.N;
            resultado.Valores["a"] = recta.A;
            resultado.Valores["b"] = recta.B;
            resultado.Valores["r2"] = recta.R2;
            resultado.Valores["s"] = recta.ErrorEstandar;
            resultado.Pasos.Add(Paso("calculo.paso.mediaX", "x̄ = Σx ÷ n", "x̄ = {0} ÷ {1} = {2}", sumaX, recta.N, recta.MediaX));
            resultado.Pasos.Add(Paso("calculo.paso.mediaY", "ȳ = Σy ÷ n", "ȳ = {0} ÷ {1} = {2}", sumaY, recta.N, recta.MediaY));
            resultado.Pasos.Add(Paso("calculo.paso.pendiente", "b = Σ(x − x̄)(y − ȳ) ÷ Σ(x − x̄)²", "b = {0} ÷ {1} = {2}", recta.Sxy, recta.Sxx, recta.B));
            resultado.Pasos.Add(Paso("calculo.paso.ordenada", "a = ȳ − b · x̄", "a = {0} − {1} × {2} = {3}", recta.MediaY, recta.B, recta.MediaX, recta.A));
            resultado.Pasos.Add(Paso("calculo.paso.recta", "ŷ = a + b · x", "ŷ = {0} + {1} · x", recta.A, recta.B));
            resultado.Pasos.Add(Paso("calculo.paso.r2", "R² = 1 − Σ(y − ŷ)² ÷ Σ(y − ȳ)²", "R² = 1 − {0} ÷ {1} = {2}", recta.Sse, recta.Syy, recta.R2));
            resultado.Pasos.Add(Paso("calculo.paso.desvioResiduos", "s = √(Σ(y − ŷ)² ÷ (n − 2))", "s = √({0} ÷ {1}) = {2}", recta.Sse, recta.N - 2, recta.ErrorEstandar));
            resultado.Pasos.Add(Paso("calculo.paso.residuo", "z = (y − ŷ) ÷ s", "|z| > {0}", Estadistica.CORTE_RESIDUO));

            var grafico = new GraficoAnalisis
            {
                Tipo = GraficoAnalisis.DISPERSION,
                ClaveEjeX = "calculo.ejeCirculacion",
                ClaveEjeY = "calculo.ejeVentasM2",
                ClavesColumnas = { "calculo.colCirculacion", "calculo.colVentasM2", "calculo.colEsperado", "calculo.colResiduo", "calculo.colZ" }
            };
            foreach (PuntoAnalisis p in puntos.OrderByDescending(p => p.Y))
            {
                decimal esperado = recta.Estimar(p.X);
                decimal residuo = p.Y - esperado;
                decimal z = recta.ErrorEstandar > 0 ? residuo / recta.ErrorEstandar : 0;
                string clase = z > Estadistica.CORTE_RESIDUO ? "arriba" : z < -Estadistica.CORTE_RESIDUO ? "abajo" : "normal";
                resultado.Filas.Add(new FilaAnalisis
                {
                    Codigo = p.Codigo,
                    Etiqueta = p.Etiqueta,
                    Valores = { p.X, p.Y, Estadistica.R(esperado), Estadistica.R(residuo), Estadistica.R(z) },
                    Clasificacion = clase
                });
                grafico.Puntos.Add(new PuntoGrafico { X = p.X, Y = p.Y, Etiqueta = p.Etiqueta, Clasificacion = clase });
            }
            decimal minimoX = puntos.Min(p => p.X), maximoX = puntos.Max(p => p.X);
            grafico.Linea.Add(new PuntoGrafico { X = minimoX, Y = recta.Estimar(minimoX) });
            grafico.Linea.Add(new PuntoGrafico { X = maximoX, Y = recta.Estimar(maximoX) });
            resultado.Grafico = grafico;
            return resultado;
        }
        internal static PasoCalculo Paso(string pClave, string pFormula, string pSustitucion, params decimal[] pNumeros)
        {
            return new PasoCalculo { ClaveDescripcion = pClave, Formula = pFormula, Sustitucion = pSustitucion, Numeros = pNumeros };
        }
    }

    /// <summary>
    /// Estrategia concreta: tendencia de las ventas por semana (y) contra el número de semana (x).
    /// La pendiente dice si el local crece o cae; la recta proyecta las próximas semanas con una banda de ±2 errores estándar.
    /// </summary>
    public class AnalisisTendencia : IAnalisisEstadistico
    {
        public const int MINIMO_SEMANAS = 4;
        public const decimal ANCHO_BANDA = 2m;

        public ResultadoAnalisis Calcular(DatosAnalisis pDatos)
        {
            var resultado = new ResultadoAnalisis
            {
                Codigo = ResultadoAnalisis.TENDENCIA,
                ClaveTitulo = "calculo.tendencia.titulo",
                ClaveExplicacion = "calculo.tendencia.explicacion"
            };
            List<PuntoAnalisis> puntos = pDatos.Puntos;
            if (puntos.Count < MINIMO_SEMANAS)
            {
                resultado.DatosSuficientes = false;
                resultado.ClaveDatosInsuficientes = "calculo.tendencia.pocasSemanas";
                resultado.ParametrosInsuficientes = new object[] { MINIMO_SEMANAS, puntos.Count };
                return resultado;
            }
            Estadistica.Recta recta = Estadistica.AjustarRecta(puntos);
            decimal sumaX = puntos.Sum(p => p.X), sumaY = puntos.Sum(p => p.Y);
            decimal porcentaje = recta.MediaY != 0 ? recta.B / recta.MediaY * 100 : 0;
            resultado.Valores["n"] = recta.N;
            resultado.Valores["a"] = recta.A;
            resultado.Valores["b"] = recta.B;
            resultado.Valores["r2"] = recta.R2;
            resultado.Valores["s"] = recta.ErrorEstandar;
            resultado.Valores["t"] = recta.T;
            resultado.Valores["porcentaje"] = porcentaje;
            resultado.Valores["media"] = recta.MediaY;
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.mediaSemana", "x̄ = Σx ÷ n", "x̄ = {0} ÷ {1} = {2}", sumaX, recta.N, recta.MediaX));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.mediaVentas", "ȳ = Σy ÷ n", "ȳ = {0} ÷ {1} = {2}", sumaY, recta.N, recta.MediaY));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.pendienteSemana", "b = Σ(x − x̄)(y − ȳ) ÷ Σ(x − x̄)²", "b = {0} ÷ {1} = {2}", recta.Sxy, recta.Sxx, recta.B));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.ordenada", "a = ȳ − b · x̄", "a = {0} − {1} × {2} = {3}", recta.MediaY, recta.B, recta.MediaX, recta.A));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.porcentajeSemana", "b ÷ ȳ × 100", "{0} ÷ {1} × 100 = {2} %", recta.B, recta.MediaY, porcentaje));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.errorEstandar", "s = √(Σ(y − ŷ)² ÷ (n − 2))", "s = √({0} ÷ {1}) = {2}", recta.Sse, recta.N - 2, recta.ErrorEstandar));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.t", "t = b ÷ (s ÷ √Σ(x − x̄)²)", "t = {0} ÷ ({1} ÷ √{2}) = {3}", recta.B, recta.ErrorEstandar, recta.Sxx, recta.T));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.banda", "ŷ ± 2 · s", "ŷ ± 2 × {0} = ŷ ± {1}", recta.ErrorEstandar, ANCHO_BANDA * recta.ErrorEstandar));

            var grafico = new GraficoAnalisis
            {
                Tipo = GraficoAnalisis.SERIE,
                ClaveEjeX = "calculo.ejeSemana",
                ClaveEjeY = "calculo.ejeVentas",
                ClavesColumnas = { "calculo.colVentas", "calculo.colEsperado", "calculo.colResiduo" }
            };
            foreach (PuntoAnalisis p in puntos)
            {
                decimal esperado = recta.Estimar(p.X);
                resultado.Filas.Add(new FilaAnalisis
                {
                    Codigo = p.Codigo,
                    Etiqueta = p.Etiqueta,
                    Valores = { p.Y, Estadistica.R(esperado), Estadistica.R(p.Y - esperado) },
                    Clasificacion = "normal"
                });
                grafico.Puntos.Add(new PuntoGrafico { X = p.X, Y = p.Y, Etiqueta = p.Etiqueta, Clasificacion = "normal" });
            }
            decimal ultimaX = puntos.Max(p => p.X);
            decimal banda = ANCHO_BANDA * recta.ErrorEstandar;
            grafico.Linea.Add(new PuntoGrafico { X = puntos.Min(p => p.X), Y = recta.Estimar(puntos.Min(p => p.X)) });
            for (int i = 1; i <= pDatos.SemanasAProyectar; i++)
            {
                decimal x = ultimaX + i;
                decimal y = recta.Estimar(x);
                resultado.Filas.Add(new FilaAnalisis
                {
                    Codigo = (int)x,
                    Etiqueta = "+" + i,
                    Valores = { null, Estadistica.R(Math.Max(0, y)), null },
                    Clasificacion = "proyeccion"
                });
            }
            decimal finX = ultimaX + pDatos.SemanasAProyectar;
            grafico.Linea.Add(new PuntoGrafico { X = finX, Y = recta.Estimar(finX) });
            // Banda de la proyección: desde la última semana real hasta la última proyectada
            for (decimal x = ultimaX; x <= finX; x++)
            {
                grafico.BandaInferior.Add(new PuntoGrafico { X = x, Y = Math.Max(0, recta.Estimar(x) - banda) });
                grafico.BandaSuperior.Add(new PuntoGrafico { X = x, Y = recta.Estimar(x) + banda });
            }
            resultado.Grafico = grafico;
            return resultado;
        }
    }
}

namespace BLL
{
    /// <summary>
    /// Estrategia concreta: curva ABC (Pareto) de los productos por importe vendido.
    /// A = los productos que suman el primer 80 % de las ventas, B = hasta el 95 %, C = el resto.
    /// Se cruza con la cobertura de stock (stock ÷ venta diaria promedio) usando sus cuartiles:
    /// un A con cobertura por debajo del primer cuartil es riesgo de quiebre; un C por encima del tercer cuartil es exceso.
    /// Datos: Y = importe vendido, X = cobertura en días (−1 = sin ventas o sin stock).
    /// </summary>
    public class AnalisisPareto : IAnalisisEstadistico
    {
        public const decimal CORTE_A = 80m;
        public const decimal CORTE_B = 95m;
        public const int MINIMO_PRODUCTOS = 3;
        private const int BARRAS_EN_GRAFICO = 40;

        public ResultadoAnalisis Calcular(DatosAnalisis pDatos)
        {
            var resultado = new ResultadoAnalisis { Codigo = ResultadoAnalisis.PARETO, ClaveTitulo = "calculo.pareto.titulo", ClaveExplicacion = "calculo.pareto.explicacion" };
            List<PuntoAnalisis> vendidos = pDatos.Puntos.Where(p => p.Y > 0).OrderByDescending(p => p.Y).ThenBy(p => p.Etiqueta).ToList();
            if (vendidos.Count < MINIMO_PRODUCTOS)
            {
                resultado.DatosSuficientes = false;
                resultado.ClaveDatosInsuficientes = "calculo.pareto.pocosProductos";
                resultado.ParametrosInsuficientes = new object[] { MINIMO_PRODUCTOS, vendidos.Count };
                return resultado;
            }
            decimal total = vendidos.Sum(p => p.Y);
            var grafico = new GraficoAnalisis
            {
                Tipo = GraficoAnalisis.BARRAS,
                ClaveEjeY = "calculo.ejeImporte",
                ClavesColumnas = { "calculo.colImporte", "calculo.colParticipacion", "calculo.colAcumulado", "calculo.colCobertura" }
            };
            decimal acumulado = 0;
            int a = 0, b = 0, c = 0;
            foreach (PuntoAnalisis p in vendidos)
            {
                decimal participacion = p.Y / total * 100;
                // El producto que cruza el 80 % (o el 95 %) todavía pertenece a la clase anterior
                string clase = acumulado < CORTE_A ? "A" : acumulado < CORTE_B ? "B" : "C";
                acumulado += participacion;
                if (clase == "A") a++; else if (clase == "B") b++; else c++;
                resultado.Filas.Add(new FilaAnalisis
                {
                    Codigo = p.Codigo,
                    Etiqueta = p.Etiqueta,
                    Valores = { p.Y, Estadistica.R(participacion), Estadistica.R(Math.Min(100, acumulado)), p.X < 0 ? (decimal?)null : Math.Round(p.X, 0) },
                    Clasificacion = clase
                });
                if (grafico.Puntos.Count < BARRAS_EN_GRAFICO)
                {
                    grafico.Puntos.Add(new PuntoGrafico { X = grafico.Puntos.Count + 1, Y = p.Y, Etiqueta = p.Etiqueta, Clasificacion = clase });
                    grafico.Linea.Add(new PuntoGrafico { X = grafico.Linea.Count + 1, Y = Math.Min(100, acumulado) });
                }
            }
            // Cuartiles de la cobertura (solo productos con ventas y stock)
            List<decimal> coberturas = vendidos.Where(p => p.X >= 0).Select(p => p.X).OrderBy(x => x).ToList();
            bool hayCuartiles = coberturas.Count >= 4;
            decimal q1 = hayCuartiles ? Cuartil(coberturas, 0.25m) : 0, q3 = hayCuartiles ? Cuartil(coberturas, 0.75m) : 0;

            resultado.Valores["total"] = total;
            resultado.Valores["a"] = a;
            resultado.Valores["b"] = b;
            resultado.Valores["c"] = c + pDatos.Puntos.Count(p => p.Y <= 0); // los que no vendieron son C
            resultado.Valores["hayCuartiles"] = hayCuartiles ? 1 : 0;
            resultado.Valores["q1"] = Math.Round(q1, 1);
            resultado.Valores["q3"] = Math.Round(q3, 1);
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.totalVentas", "Σ importe", "Σ = {0} ({1})", total, vendidos.Count));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.participacion", "% = importe ÷ Σ × 100", "% = importe ÷ {0} × 100", total));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.acumulado", "% acumulado = Σ % (de mayor a menor)", "A < {0} % ≤ B < {1} % ≤ C", CORTE_A, CORTE_B));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.clases", "A · B · C", "A = {0} · B = {1} · C = {2}", a, b, resultado.Valores["c"]));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.cobertura", "cobertura = stock ÷ (unidades vendidas ÷ días)", "n = {0}", coberturas.Count));
            if (hayCuartiles)
                resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.cuartiles", "Q1 = percentil 25 · Q3 = percentil 75", "Q1 = {0} · Q3 = {1}", Math.Round(q1, 1), Math.Round(q3, 1)));
            resultado.Grafico = grafico;
            return resultado;
        }
        // Cuartil con interpolación lineal entre los dos valores vecinos (como CUARTIL.INC de Excel)
        public static decimal Cuartil(List<decimal> pOrdenados, decimal pProporcion)
        {
            decimal posicion = (pOrdenados.Count - 1) * pProporcion;
            int abajo = (int)Math.Floor(posicion);
            int arriba = Math.Min(pOrdenados.Count - 1, abajo + 1);
            return pOrdenados[abajo] + (pOrdenados[arriba] - pOrdenados[abajo]) * (posicion - abajo);
        }
    }
}
