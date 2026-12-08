using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    public class IndicadorBLL
    {
        private IndicadorDAL indicadorDAL = new IndicadorDAL();
        private VentaDAL ventaDAL = new VentaDAL();
        private DigitoVerificador digitos = new DigitoVerificador();
        // Índice global = promedio de los puntajes z de circulación, rotación y ventas por m² (cuántos desvíos está el
        // sector del promedio del local). "Bueno" por encima de +0,5; "bajo" por debajo de −0,5; "regular" en el medio.
        public const decimal CORTE_INDICE = 0.5m;
        public const int SEMANAS_TENDENCIA = 12;
        public const int SEMANAS_PROYECCION = 4;

        // pPeriodoHasta null = hasta hoy. Si el período hasta es el mes en curso, se cuenta hasta hoy
        public List<IndicadorSectorListado> CalcularIndicadoresPorSector(int pCodigoLocal, string pPeriodoDesde, string pPeriodoHasta = null)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            List<IndicadorSectorListado> indicadores = indicadorDAL.CalcularIndicadoresPorSector(pCodigoLocal, pPeriodoDesde, pPeriodoHasta);
            DateTime inicio = InicioDelPeriodo(pPeriodoDesde);
            DateTime fin = pPeriodoHasta == null ? DateTime.Today : FinDelMes(InicioDelPeriodo(pPeriodoHasta));
            int meses = Math.Max(1, (fin.Year - inicio.Year) * 12 + fin.Month - inicio.Month + 1);
            int dias = Math.Max(1, (fin - inicio).Days + 1);
            foreach (var ind in indicadores)
            {
                // Rotación mensual: qué % del stock actual se vende por mes
                ind.Rotacion = ind.StockDisponible > 0 ? Math.Round(ind.UnidadesVendidas / (decimal)meses / ind.StockDisponible * 100, 1) : 0;
                // Cobertura: cuántos días alcanza el stock al ritmo de venta diario del período
                ind.CoberturaDias = ind.StockDisponible > 0 && ind.UnidadesVendidas > 0
                    ? Math.Round(ind.StockDisponible / (ind.UnidadesVendidas / (decimal)dias), 0) : (decimal?)null;
            }
            AsignarIndices(indicadores, EscalaIndice.Calcular(indicadores));
            return indicadores;
        }
        public decimal CompletarVariacion(int pCodigoLocal, int pMeses, List<IndicadorSectorListado> pIndicadores)
        {
            DateTime hoy = DateTime.Today;
            DateTime inicioActual = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-(Math.Max(pMeses, 1) - 1));
            return CompletarVariacion(pCodigoLocal, inicioActual, hoy, pIndicadores);
        }
        public decimal CompletarVariacion(int pCodigoLocal, DateTime pDesde, DateTime pHasta, List<IndicadorSectorListado> pIndicadores)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            DateTime inicioActual = new DateTime(pDesde.Year, pDesde.Month, 1);
            int meses = Math.Max(1, (pHasta.Year - inicioActual.Year) * 12 + pHasta.Month - inicioActual.Month + 1);
            DateTime inicioAnterior = inicioActual.AddMonths(-meses);
            DateTime finAnterior = pHasta.AddMonths(-meses);
            Dictionary<int, decimal> anteriores = indicadorDAL.ObtenerVentasPorSectorEntreFechas(pCodigoLocal, inicioAnterior, finAnterior);
            foreach (var ind in pIndicadores)
            {
                decimal anterior;
                ind.VentasAnterior = anteriores.TryGetValue(ind.CodigoSector, out anterior) ? anterior : 0;
                ind.VariacionVentas = Variacion(ind.Ventas, ind.VentasAnterior);
            }
            return ventaDAL.ObtenerTotalVentasEntreFechas(pCodigoLocal, inicioAnterior, finAnterior);
        }
        public static decimal? Variacion(decimal pActual, decimal pAnterior)
        {
            if (pAnterior <= 0) return null;
            return Math.Round((pActual - pAnterior) / pAnterior * 100, 1);
        }

        // Ventas del local de los últimos meses (incluido el actual, marcado como "en curso")
        public List<VentaMensual> ObtenerEvolucionVentas(int pCodigoLocal, int pMeses)
        {
            DateTime primerMes = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-(pMeses - 1));
            return ObtenerEvolucionVentas(pCodigoLocal, primerMes, DateTime.Today);
        }
        // Ventas del local mes por mes entre dos meses inclusive (los meses sin ventas van en 0)
        public List<VentaMensual> ObtenerEvolucionVentas(int pCodigoLocal, DateTime pDesde, DateTime pHasta)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            DateTime primerMes = new DateTime(pDesde.Year, pDesde.Month, 1);
            DateTime ultimoMes = new DateTime(pHasta.Year, pHasta.Month, 1);
            string mesEnCurso = DateTime.Today.ToString("yyyy-MM");
            Dictionary<string, decimal> ventas = ventaDAL.ObtenerVentasPorMes(pCodigoLocal, primerMes.ToString("yyyy-MM"), ultimoMes.ToString("yyyy-MM"));
            var evolucion = new List<VentaMensual>();
            for (DateTime mes = primerMes; mes <= ultimoMes; mes = mes.AddMonths(1))
            {
                string periodo = mes.ToString("yyyy-MM");
                decimal monto;
                evolucion.Add(new VentaMensual { Periodo = periodo, Monto = ventas.TryGetValue(periodo, out monto) ? monto : 0, EnCurso = periodo == mesEnCurso });
            }
            return evolucion;
        }

        //Un registro por sector e indicador. Si ya existe se actualiza (solo si cambió el valor)
        public void GuardarIndicadores(int pCodigoLocal, string pPeriodo, List<IndicadorSectorListado> pIndicadores)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            var existentes = new Dictionary<string, IndicadorBE>();
            foreach (IndicadorBE ind in indicadorDAL.ObtenerIndicadoresDelPeriodo(pCodigoLocal, pPeriodo))
            {
                existentes[ind.CodigoSector + "|" + ind.TipoIndicador] = ind;
            }
            var modificados = new List<object>();
            foreach (var ind in pIndicadores)
            {
                GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Ventas", ind.Ventas, "$");
                GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Circulación", ind.Circulacion, "%");
                GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Rotación", ind.Rotacion, "%/mes");
                GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Índice Global", ind.IndiceGlobal, "z");
                if (ind.Margen != null) GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Margen", ind.Margen.Value, "%");
                if (ind.VentasPorM2 != null) GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Ventas por m²", ind.VentasPorM2.Value, "$/m²");
                if (ind.Superficie != null) GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Superficie", ind.Superficie.Value, "m²");
                if (ind.CoberturaDias != null) GuardarUnIndicador(existentes, modificados, pCodigoLocal, ind.CodigoSector, pPeriodo, "Cobertura", ind.CoberturaDias.Value, "días");
            }
            if (modificados.Count > 0) digitos.ActualizarDigitoFilas("Indicador", modificados);
        }
        private void GuardarUnIndicador(Dictionary<string, IndicadorBE> pExistentes, List<object> pModificados, int codigoLocal, int codigoSector, string periodo, string nombre, decimal valor, string unidad)
        {
            IndicadorBE existente;
            if (pExistentes.TryGetValue(codigoSector + "|" + nombre, out existente))
            {
                if (existente.Valor == valor) return;
                indicadorDAL.ActualizarIndicador(existente.CodigoIndicador, valor, DateTime.Now);
                pModificados.Add(existente.CodigoIndicador);
                return;
            }
            var indicador = new IndicadorBE
            {
                CodigoLocal = codigoLocal,
                CodigoSector = codigoSector,
                Nombre = nombre,
                TipoIndicador = nombre,
                Fecha = DateTime.Now,
                Periodo = periodo,
                Valor = valor,
                UnidadMedida = unidad
            };
            pModificados.Add(indicadorDAL.AgregarIndicador(indicador));
        }

        #region Índice global
        private static DateTime InicioDelPeriodo(string pPeriodoDesde)
        {
            DateTime inicio;
            if (DateTime.TryParseExact(pPeriodoDesde + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out inicio)) return inicio;
            return new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        }
        // Último día del mes, sin pasar de hoy
        private static DateTime FinDelMes(DateTime pInicioMes)
        {
            DateTime fin = pInicioMes.AddMonths(1).AddDays(-1);
            return fin > DateTime.Today ? DateTime.Today : fin;
        }
        // Promedio y desvío de cada indicador entre los sectores del local: la escala del puntaje z.
        // En un escenario se usa la escala de los valores REALES, así lo proyectado se mide con la misma vara.
        public class EscalaIndice
        {
            public decimal MediaCirculacion, DesvioCirculacion, MediaRotacion, DesvioRotacion, MediaVentasM2, DesvioVentasM2;
            public int Sectores, SectoresConStock, SectoresConSuperficie;
            public static EscalaIndice Calcular(List<IndicadorSectorListado> pIndicadores)
            {
                List<decimal> circulacion = pIndicadores.Select(i => i.Circulacion).ToList();
                List<decimal> rotacion = pIndicadores.Where(i => i.StockDisponible > 0).Select(i => i.Rotacion).ToList();
                List<decimal> ventasM2 = pIndicadores.Where(i => i.VentasPorM2 != null).Select(i => i.VentasPorM2.Value).ToList();
                return new EscalaIndice
                {
                    Sectores = circulacion.Count,
                    SectoresConStock = rotacion.Count,
                    SectoresConSuperficie = ventasM2.Count,
                    MediaCirculacion = Estadistica.Media(circulacion),
                    DesvioCirculacion = Estadistica.Desvio(circulacion),
                    MediaRotacion = Estadistica.Media(rotacion),
                    DesvioRotacion = Estadistica.Desvio(rotacion),
                    MediaVentasM2 = Estadistica.Media(ventasM2),
                    DesvioVentasM2 = Estadistica.Desvio(ventasM2)
                };
            }
        }
        private static decimal? PuntajeZ(decimal? pValor, decimal pMedia, decimal pDesvio)
        {
            if (pValor == null) return null;
            return pDesvio > 0 ? (pValor.Value - pMedia) / pDesvio : 0;
        }
        public static decimal? ZCirculacion(IndicadorSectorListado pInd, EscalaIndice pEscala)
        {
            return PuntajeZ(pInd.Circulacion, pEscala.MediaCirculacion, pEscala.DesvioCirculacion);
        }
        public static decimal? ZRotacion(IndicadorSectorListado pInd, EscalaIndice pEscala)
        {
            return pInd.StockDisponible > 0 ? PuntajeZ(pInd.Rotacion, pEscala.MediaRotacion, pEscala.DesvioRotacion) : null;
        }
        public static decimal? ZVentasM2(IndicadorSectorListado pInd, EscalaIndice pEscala)
        {
            return PuntajeZ(pInd.VentasPorM2, pEscala.MediaVentasM2, pEscala.DesvioVentasM2);
        }
        // Promedio de los puntajes z que el sector tiene (sin stock no hay rotación; sin superficie no hay ventas por m²)
        public static decimal CalcularIndice(IndicadorSectorListado pInd, EscalaIndice pEscala)
        {
            var puntajes = new[] { ZCirculacion(pInd, pEscala), ZRotacion(pInd, pEscala), ZVentasM2(pInd, pEscala) }.Where(z => z != null).Select(z => z.Value).ToList();
            return puntajes.Count == 0 ? 0 : Estadistica.R(puntajes.Average());
        }
        private static void AsignarIndices(List<IndicadorSectorListado> pIndicadores, EscalaIndice pEscala)
        {
            foreach (var ind in pIndicadores)
            {
                ind.IndiceGlobal = CalcularIndice(ind, pEscala);
                ind.ClaseIndiceGlobal = ClasificarIndice(ind.IndiceGlobal);
            }
        }
        public static string ClasificarIndice(decimal pIndice)
        {
            if (pIndice > CORTE_INDICE) return "etiqueta-activo";
            if (pIndice >= -CORTE_INDICE) return "etiqueta-bloqueado";
            return "etiqueta-inactivo";
        }
        #endregion

        #region Análisis estadísticos (Strategy: este es el CONTEXTO)
        public ResultadoAnalisis Analizar(IAnalisisEstadistico pAnalisis, DatosAnalisis pDatos)
        {
            return pAnalisis.Calcular(pDatos);
        }
        // Regresión: un punto por sector con superficie (x = circulación, y = ventas por m²)
        public ResultadoAnalisis AnalizarRegresion(List<IndicadorSectorListado> pIndicadores)
        {
            var datos = new DatosAnalisis();
            foreach (var ind in pIndicadores.Where(i => i.VentasPorM2 != null))
                datos.Puntos.Add(new PuntoAnalisis { Codigo = ind.CodigoSector, Etiqueta = ind.Sector, X = ind.Circulacion, Y = Math.Round(ind.VentasPorM2.Value, 2) });
            return Analizar(new AnalisisRegresion(), datos);
        }
        // Tendencia: ventas del local por semana (bloques de 7 días que terminan hoy), desde la primera semana con ventas
        public ResultadoAnalisis AnalizarTendencia(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            DateTime hoy = DateTime.Today;
            DateTime inicio = hoy.AddDays(-7 * SEMANAS_TENDENCIA + 1);
            Dictionary<DateTime, decimal> porDia = ventaDAL.ObtenerVentasPorDia(pCodigoLocal, inicio, hoy);
            var semanas = new List<PuntoAnalisis>();
            for (int k = 0; k < SEMANAS_TENDENCIA; k++)
            {
                DateTime desde = inicio.AddDays(7 * k), hasta = desde.AddDays(6);
                decimal total = porDia.Where(d => d.Key >= desde && d.Key <= hasta).Sum(d => d.Value);
                if (semanas.Count == 0 && total <= 0) continue; // antes de la primera venta no hay datos del local
                semanas.Add(new PuntoAnalisis { Codigo = semanas.Count + 1, X = semanas.Count + 1, Y = total, Etiqueta = desde.ToString("dd/MM") + "–" + hasta.ToString("dd/MM") });
            }
            return Analizar(new AnalisisTendencia(), new DatosAnalisis { Puntos = semanas, SemanasAProyectar = SEMANAS_PROYECCION });
        }
        // El índice global también se muestra paso a paso: promedio y desvío de cada indicador, y el puntaje de cada sector
        public ResultadoAnalisis AnalizarIndice(List<IndicadorSectorListado> pIndicadores)
        {
            var resultado = new ResultadoAnalisis { Codigo = ResultadoAnalisis.INDICE, ClaveTitulo = "calculo.indice.titulo", ClaveExplicacion = "calculo.indice.explicacion" };
            if (pIndicadores.Count < 2)
            {
                resultado.DatosSuficientes = false;
                resultado.ClaveDatosInsuficientes = "calculo.indice.pocosSectores";
                return resultado;
            }
            EscalaIndice escala = EscalaIndice.Calcular(pIndicadores);
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.escalaCirculacion", "x̄, s", "x̄ = {0} · s = {1} · n = {2}", escala.MediaCirculacion, escala.DesvioCirculacion, escala.Sectores));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.escalaRotacion", "x̄, s", "x̄ = {0} · s = {1} · n = {2}", escala.MediaRotacion, escala.DesvioRotacion, escala.SectoresConStock));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.escalaVentasM2", "x̄, s", "x̄ = {0} · s = {1} · n = {2}", escala.MediaVentasM2, escala.DesvioVentasM2, escala.SectoresConSuperficie));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.puntajeZ", "z = (x − x̄) ÷ s", "z = (x − x̄) ÷ s"));
            resultado.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.indice", "índice = (z₁ + z₂ + z₃) ÷ 3", "> +{0} · ±{0} · < −{0}", CORTE_INDICE));
            var grafico = new GraficoAnalisis
            {
                Tipo = GraficoAnalisis.BARRAS,
                ClaveEjeY = "calculo.ejeIndice",
                ClavesColumnas = { "calculo.colZCirculacion", "calculo.colZRotacion", "calculo.colZVentasM2", "calculo.colIndice" }
            };
            int orden = 0;
            foreach (var ind in pIndicadores.OrderByDescending(i => i.IndiceGlobal))
            {
                string clase = ind.IndiceGlobal > CORTE_INDICE ? "arriba" : ind.IndiceGlobal < -CORTE_INDICE ? "abajo" : "normal";
                resultado.Filas.Add(new FilaAnalisis
                {
                    Codigo = ind.CodigoSector,
                    Etiqueta = ind.Sector,
                    Valores = { Redondear(ZCirculacion(ind, escala)), Redondear(ZRotacion(ind, escala)), Redondear(ZVentasM2(ind, escala)), ind.IndiceGlobal },
                    Clasificacion = clase
                });
                grafico.Puntos.Add(new PuntoGrafico { X = ++orden, Y = ind.IndiceGlobal, Etiqueta = ind.Sector, Clasificacion = clase });
            }
            resultado.Grafico = grafico;
            return resultado;
        }
        private static decimal? Redondear(decimal? pValor)
        {
            return pValor == null ? (decimal?)null : Estadistica.R(pValor.Value);
        }
        #endregion
        private class CoeficienteCambio
        {
            public decimal DeltaCirculacion { get; set; }
            public decimal DeltaVentas { get; set; }
            public decimal DeltaSuperficie { get; set; }
        }
        private static readonly Dictionary<string, CoeficienteCambio> COEFICIENTES = new Dictionary<string, CoeficienteCambio>
        {
            { "Mover al frente", new CoeficienteCambio { DeltaCirculacion = 15m, DeltaVentas = 10m } },
            { "Mover al fondo", new CoeficienteCambio { DeltaCirculacion = -15m, DeltaVentas = -10m } },
            { "Ampliar superficie", new CoeficienteCambio { DeltaCirculacion = 5m, DeltaVentas = 12m, DeltaSuperficie = 20m } },
            { "Reducir superficie", new CoeficienteCambio { DeltaCirculacion = -5m, DeltaVentas = -8m, DeltaSuperficie = -20m } },
            { "Reubicar productos destacados", new CoeficienteCambio { DeltaCirculacion = 8m, DeltaVentas = 6m } }
        };
        // Supuestos de la simulación, para mostrarlos en Escenarios y Comparación ("¿de dónde salen los números?")
        public static List<SupuestoSimulacion> ObtenerSupuestos()
        {
            return COEFICIENTES.Select(c => new SupuestoSimulacion
            {
                Accion = c.Key,
                DeltaCirculacion = c.Value.DeltaCirculacion,
                DeltaVentas = c.Value.DeltaVentas,
                DeltaSuperficie = c.Value.DeltaSuperficie
            }).ToList();
        }
        // pPlanoEscenario: plano propuesto de un escenario dibujado. Si está, la superficie de cada sector dibujado sale del plano
        // (celdas x m²) en lugar del porcentaje fijo de "Ampliar/Reducir superficie".
        public List<IndicadorSectorListado> ProyectarIndicadores(List<IndicadorSectorListado> pIndicadoresReales, List<EscenarioCambio> pCambios, PlanoLocal pPlanoEscenario = null)
        {
            Dictionary<int, MetricaSectorPlano> metricasPlano = pPlanoEscenario == null ? new Dictionary<int, MetricaSectorPlano>() : GeometriaPlano.CalcularMetricas(pPlanoEscenario);
            // Un sector puede tener más de una acción (en un escenario dibujado: moverse y agrandarse); se aplican todas
            var accionesPorCodigo = new Dictionary<int, List<string>>();
            var accionesPorNombre = new Dictionary<string, List<string>>();
            foreach (var cambio in pCambios)
            {
                if (cambio.CodigoSector != null && !string.IsNullOrEmpty(cambio.Accion))
                {
                    if (!accionesPorCodigo.ContainsKey(cambio.CodigoSector.Value)) accionesPorCodigo[cambio.CodigoSector.Value] = new List<string>();
                    accionesPorCodigo[cambio.CodigoSector.Value].Add(cambio.Accion);
                    continue;
                }
                int pos = cambio.Descripcion == null ? -1 : cambio.Descripcion.IndexOf(": ");
                if (pos > 0)
                {
                    string nombre = cambio.Descripcion.Substring(0, pos);
                    if (!accionesPorNombre.ContainsKey(nombre)) accionesPorNombre[nombre] = new List<string>();
                    accionesPorNombre[nombre].Add(cambio.Descripcion.Substring(pos + 2));
                }
            }
            // El índice proyectado se mide con la escala (promedio y desvío) de los valores REALES, así dos escenarios comparten la misma vara
            EscalaIndice escala = EscalaIndice.Calcular(pIndicadoresReales);
            var proyectados = new List<IndicadorSectorListado>();
            foreach (var real in pIndicadoresReales)
            {
                decimal ventasProyectadas = real.Ventas;
                decimal circulacionProyectada = real.Circulacion;
                decimal? superficieProyectada = real.Superficie;
                List<string> acciones;
                if (!accionesPorCodigo.TryGetValue(real.CodigoSector, out acciones) && !accionesPorNombre.TryGetValue(real.Sector, out acciones)) acciones = new List<string>();
                foreach (string accion in acciones)
                {
                    CoeficienteCambio coef;
                    if (!COEFICIENTES.TryGetValue(accion, out coef)) continue;
                    ventasProyectadas = ventasProyectadas * (1 + coef.DeltaVentas / 100);
                    circulacionProyectada = Math.Max(0, Math.Min(100, circulacionProyectada * (1 + coef.DeltaCirculacion / 100)));
                    if (superficieProyectada != null) superficieProyectada = Math.Round(superficieProyectada.Value * (1 + coef.DeltaSuperficie / 100), 2);
                }
                MetricaSectorPlano metrica;
                if (metricasPlano.TryGetValue(real.CodigoSector, out metrica)) superficieProyectada = metrica.Superficie;
                decimal? ventasM2Proyectadas = DAL.IndicadorDAL.CalcularVentasPorM2(ventasProyectadas, superficieProyectada);
                var proyectado = new IndicadorSectorListado
                {
                    CodigoSector = real.CodigoSector,
                    Sector = real.Sector,
                    Ventas = Math.Round(ventasProyectadas, 2),
                    Margen = real.Margen, // el escenario cambia ubicación y superficie, no precios ni costos
                    Superficie = superficieProyectada,
                    VentasPorM2 = ventasM2Proyectadas,
                    Circulacion = Math.Round(circulacionProyectada, 1),
                    Rotacion = real.Rotacion,
                    CoberturaDias = real.CoberturaDias,
                    UnidadesVendidas = real.UnidadesVendidas,
                    StockDisponible = real.StockDisponible
                };
                proyectado.IndiceGlobal = CalcularIndice(proyectado, escala);
                proyectado.ClaseIndiceGlobal = ClasificarIndice(proyectado.IndiceGlobal);
                proyectados.Add(proyectado);
            }
            return proyectados;
        }
    }
}
