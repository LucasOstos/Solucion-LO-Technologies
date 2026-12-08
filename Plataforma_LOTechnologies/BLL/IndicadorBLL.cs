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
        // Tendencia: ventas del local por semana (bloques de 7 días que terminan hoy). Una semana sin ventas se toma como
        // dato que falta (no se cargaron ventas), no como cero: si no, unas semanas vacías tiran la recta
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
                if (total <= 0) continue;
                semanas.Add(new PuntoAnalisis { Codigo = k + 1, X = k + 1, Y = total, Etiqueta = desde.ToString("dd/MM") + "–" + hasta.ToString("dd/MM") });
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
        #region Proyección de escenarios (sin supuestos fijos)
        public const string ACCION_REUBICAR = "Reubicar productos destacados";

        public List<IndicadorSectorListado> ProyectarIndicadores(int pCodigoLocal, List<IndicadorSectorListado> pIndicadoresReales, List<EscenarioCambio> pCambios, PlanoLocal pPlanoEscenario = null)
        {
            ResultadoAnalisis calculo;
            return ProyectarIndicadores(pCodigoLocal, pIndicadoresReales, pCambios, pPlanoEscenario, out calculo);
        }
        // Cadena de la proyección, con dos rectas ajustadas con los datos del propio local:
        //   1. circulación = a₁ + b₁ · pasos desde la entrada (sectores del plano vigente)  → circulación' = circulación + b₁ × (pasos' − pasos)
        //   2. ventas/m² = a₂ + b₂ · circulación (la regresión de Indicadores)              → ventas/m²' = ventas/m² + b₂ × (circulación' − circulación)
        //   3. ventas' = ventas/m²' × superficie'
        // Los pasos y la superficie nuevos salen del plano dibujado del escenario. En un escenario hecho con la lista de acciones:
        // "Mover al frente/al fondo" toma la distancia del sector más cerca/más lejos de la entrada, "Ampliar/Reducir" toma la superficie
        // del siguiente sector más grande/más chico, y "Reubicar productos destacados" lleva las ventas/m² hasta lo esperado para su circulación.
        public List<IndicadorSectorListado> ProyectarIndicadores(int pCodigoLocal, List<IndicadorSectorListado> pIndicadoresReales, List<EscenarioCambio> pCambios,
                                                                 PlanoLocal pPlanoEscenario, out ResultadoAnalisis pCalculo)
        {
            Dictionary<int, List<string>> acciones = AgruparAcciones(pIndicadoresReales, pCambios);
            LayoutBE vigente = new LayoutDAL().ObtenerLayoutVigente(pCodigoLocal);
            PlanoLocal planoVigente = vigente == null ? null : new PlanoDAL().ObtenerPlano(vigente.CodigoLayout);
            Dictionary<int, MetricaSectorPlano> antes = planoVigente == null ? new Dictionary<int, MetricaSectorPlano>() : GeometriaPlano.CalcularMetricas(planoVigente);
            Dictionary<int, MetricaSectorPlano> despues = pPlanoEscenario == null ? null : GeometriaPlano.CalcularMetricas(pPlanoEscenario);

            // Recta 1: circulación contra distancia a la entrada
            List<PuntoAnalisis> puntosDistancia = pIndicadoresReales
                .Where(r => antes.ContainsKey(r.CodigoSector) && antes[r.CodigoSector].PasosDesdeEntrada != null)
                .Select(r => new PuntoAnalisis { Codigo = r.CodigoSector, Etiqueta = r.Sector, X = antes[r.CodigoSector].PasosDesdeEntrada.Value, Y = r.Circulacion }).ToList();
            Estadistica.Recta recta1 = puntosDistancia.Count >= AnalisisRegresion.MINIMO_SECTORES ? Estadistica.AjustarRecta(puntosDistancia) : null;
            if (recta1 != null && recta1.Sxx == 0) recta1 = null;
            // Recta 2: ventas por m² contra circulación
            ResultadoAnalisis regresion = AnalizarRegresion(pIndicadoresReales);
            bool hayRecta2 = regresion.DatosSuficientes;
            decimal a2 = regresion.Valor("a"), b2 = regresion.Valor("b");

            List<int> pasosConocidos = antes.Values.Where(m => m.PasosDesdeEntrada != null).Select(m => m.PasosDesdeEntrada.Value).ToList();
            List<decimal> superficies = pIndicadoresReales.Where(r => r.Superficie > 0).Select(r => r.Superficie.Value).OrderBy(s => s).ToList();
            decimal circulacionMaxima = pIndicadoresReales.Count > 0 ? pIndicadoresReales.Max(r => r.Circulacion) : 0;
            decimal circulacionMinima = pIndicadoresReales.Count > 0 ? pIndicadoresReales.Min(r => r.Circulacion) : 0;

            pCalculo = ArmarCalculoProyeccion(recta1, regresion, puntosDistancia);
            bool huboReubicacion = false;
            EscalaIndice escala = EscalaIndice.Calcular(pIndicadoresReales);
            var proyectados = new List<IndicadorSectorListado>();
            foreach (var real in pIndicadoresReales)
            {
                List<string> delSector;
                if (!acciones.TryGetValue(real.CodigoSector, out delSector)) delSector = new List<string>();
                MetricaSectorPlano metricaAntes, metricaDespues = null;
                antes.TryGetValue(real.CodigoSector, out metricaAntes);
                int? pasosAntes = metricaAntes?.PasosDesdeEntrada, pasosDespues = pasosAntes;
                decimal? superficie = real.Superficie;
                bool moverFrente = delSector.Contains(GeometriaPlano.ACCION_MOVER_FRENTE), moverFondo = delSector.Contains(GeometriaPlano.ACCION_MOVER_FONDO);
                if (despues != null && despues.TryGetValue(real.CodigoSector, out metricaDespues))
                {
                    pasosDespues = metricaDespues.PasosDesdeEntrada;
                    // La superficie del plano propuesto solo se toma si cambia respecto del plano vigente
                    if (metricaAntes == null || metricaDespues.Superficie != metricaAntes.Superficie) superficie = metricaDespues.Superficie;
                }
                else
                {
                    if (moverFrente && pasosConocidos.Count > 0) pasosDespues = pasosConocidos.Min();
                    if (moverFondo && pasosConocidos.Count > 0) pasosDespues = pasosConocidos.Max();
                    if (delSector.Contains(GeometriaPlano.ACCION_AMPLIAR) && real.Superficie != null)
                        superficie = superficies.Where(s => s > real.Superficie.Value).DefaultIfEmpty(real.Superficie.Value).Min();
                    if (delSector.Contains(GeometriaPlano.ACCION_REDUCIR) && real.Superficie != null)
                        superficie = superficies.Where(s => s < real.Superficie.Value).DefaultIfEmpty(real.Superficie.Value).Max();
                }
                // 1. Circulación
                decimal circulacion = real.Circulacion;
                if (recta1 != null && pasosAntes != null && pasosDespues != null && pasosDespues != pasosAntes)
                    circulacion = Math.Max(0, Math.Min(100, real.Circulacion + recta1.B * (pasosDespues.Value - pasosAntes.Value)));
                else if (planoVigente == null && moverFrente) circulacion = circulacionMaxima; // sin plano: la circulación del sector con más tránsito
                else if (planoVigente == null && moverFondo) circulacion = circulacionMinima;
                circulacion = Math.Round(circulacion, 1);
                // 2. Ventas por m²
                decimal? ventasM2 = real.VentasPorM2;
                if (ventasM2 != null && hayRecta2) ventasM2 = Math.Max(0, ventasM2.Value + b2 * (circulacion - real.Circulacion));
                if (delSector.Contains(ACCION_REUBICAR) && ventasM2 != null && hayRecta2)
                {
                    ventasM2 = Math.Max(ventasM2.Value, a2 + b2 * circulacion);
                    huboReubicacion = true;
                }
                // 3. Ventas (si no cambió nada se dejan las reales, sin redondeos)
                bool cambio = circulacion != real.Circulacion || superficie != real.Superficie || ventasM2 != real.VentasPorM2;
                decimal ventas = real.Ventas;
                if (cambio && ventasM2 != null && superficie > 0) ventas = ventasM2.Value * superficie.Value;
                else if (cambio && hayRecta2 && a2 + b2 * real.Circulacion > 0 && a2 + b2 * circulacion > 0)
                    ventas = real.Ventas * (a2 + b2 * circulacion) / (a2 + b2 * real.Circulacion); // sin superficie: proporcional a lo esperado
                ventas = Math.Round(ventas, 2);
                var proyectado = new IndicadorSectorListado
                {
                    CodigoSector = real.CodigoSector,
                    Sector = real.Sector,
                    Ventas = ventas,
                    Margen = real.Margen, // el escenario cambia ubicación y superficie, no precios ni costos
                    Superficie = superficie,
                    VentasPorM2 = cambio ? DAL.IndicadorDAL.CalcularVentasPorM2(ventas, superficie) : real.VentasPorM2,
                    Circulacion = circulacion,
                    Rotacion = real.Rotacion,
                    CoberturaDias = real.CoberturaDias,
                    UnidadesVendidas = real.UnidadesVendidas,
                    StockDisponible = real.StockDisponible
                };
                proyectado.IndiceGlobal = CalcularIndice(proyectado, escala);
                proyectado.ClaseIndiceGlobal = ClasificarIndice(proyectado.IndiceGlobal);
                proyectados.Add(proyectado);
                if (cambio || pasosDespues != pasosAntes)
                {
                    pCalculo.Filas.Add(new FilaAnalisis
                    {
                        Codigo = real.CodigoSector,
                        Etiqueta = real.Sector,
                        Valores = { pasosAntes, pasosDespues, real.Circulacion, circulacion, ventasM2 == null ? (decimal?)null : Estadistica.R(ventasM2.Value), superficie, real.Ventas, ventas },
                        Clasificacion = ventas > real.Ventas ? "sube" : ventas < real.Ventas ? "baja" : "normal"
                    });
                    if (recta1 != null && pasosDespues != null)
                        pCalculo.Grafico.Puntos.Add(new PuntoGrafico { X = pasosDespues.Value, Y = circulacion, Etiqueta = real.Sector + " ′", Clasificacion = "proyeccion" });
                }
            }
            // La recta 1 se dibuja sobre todo el rango de pasos, incluidos los del escenario
            if (recta1 != null && pCalculo.Grafico.Puntos.Count > 0)
            {
                decimal minimo = pCalculo.Grafico.Puntos.Min(p => p.X), maximo = pCalculo.Grafico.Puntos.Max(p => p.X);
                pCalculo.Grafico.Linea.Clear();
                pCalculo.Grafico.Linea.Add(new PuntoGrafico { X = minimo, Y = recta1.Estimar(minimo) });
                pCalculo.Grafico.Linea.Add(new PuntoGrafico { X = maximo, Y = recta1.Estimar(maximo) });
            }
            if (pCalculo.Filas.Count == 0)
                pCalculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.sinCambios", "ventas′ = ventas", "ventas′ = ventas"));
            if (huboReubicacion)
                pCalculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.reubicar", "ventas/m²′ = máx(ventas/m²′, a₂ + b₂ · circulación′)", "a₂ = {0} · b₂ = {1}", a2, b2));
            return proyectados;
        }
        // Acciones de cada sector (por código o, en escenarios viejos, por el nombre en la descripción "Sector: Acción")
        private static Dictionary<int, List<string>> AgruparAcciones(List<IndicadorSectorListado> pReales, List<EscenarioCambio> pCambios)
        {
            var acciones = new Dictionary<int, List<string>>();
            foreach (var cambio in pCambios ?? new List<EscenarioCambio>())
            {
                int? codigo = cambio.CodigoSector;
                string accion = cambio.Accion;
                if ((codigo == null || string.IsNullOrEmpty(accion)) && cambio.Descripcion != null)
                {
                    int pos = cambio.Descripcion.IndexOf(": ");
                    if (pos <= 0) continue;
                    string nombre = cambio.Descripcion.Substring(0, pos);
                    codigo = pReales.FirstOrDefault(r => r.Sector == nombre)?.CodigoSector;
                    accion = cambio.Descripcion.Substring(pos + 2);
                }
                if (codigo == null || string.IsNullOrEmpty(accion)) continue;
                if (!acciones.ContainsKey(codigo.Value)) acciones[codigo.Value] = new List<string>();
                acciones[codigo.Value].Add(accion);
            }
            return acciones;
        }
        // Pasos del "Ver cálculo" de un escenario: las dos rectas y cómo se encadenan
        private static ResultadoAnalisis ArmarCalculoProyeccion(Estadistica.Recta pRecta1, ResultadoAnalisis pRegresion, List<PuntoAnalisis> pPuntosDistancia)
        {
            var calculo = new ResultadoAnalisis { Codigo = "proyeccion", ClaveTitulo = "calculo.proyeccion.titulo", ClaveExplicacion = "calculo.proyeccion.explicacion" };
            if (pRecta1 != null)
                calculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.rectaDistancia", "circulación = a₁ + b₁ · pasos", "circulación = {0} + {1} · pasos · R² = {2} · n = {3}",
                    Estadistica.R(pRecta1.A), Estadistica.R(pRecta1.B), Estadistica.R(pRecta1.R2), pRecta1.N));
            else
                calculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.sinRectaDistancia", "circulación′ = circulación", "n < {0}", AnalisisRegresion.MINIMO_SECTORES));
            if (pRegresion.DatosSuficientes)
                calculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.rectaCirculacion", "ventas/m² = a₂ + b₂ · circulación", "ventas/m² = {0} + {1} · circulación · R² = {2}",
                    Estadistica.R(pRegresion.Valor("a")), Estadistica.R(pRegresion.Valor("b")), Estadistica.R(pRegresion.Valor("r2"))));
            else
                calculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.sinRectaCirculacion", "ventas/m²′ = ventas/m²", "n < {0}", AnalisisRegresion.MINIMO_SECTORES));
            calculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.nuevaCirculacion", "circulación′ = circulación + b₁ × (pasos′ − pasos)", "b₁ = {0}", pRecta1 == null ? 0 : Estadistica.R(pRecta1.B)));
            calculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.nuevasVentasM2", "ventas/m²′ = ventas/m² + b₂ × (circulación′ − circulación)", "b₂ = {0}", pRegresion.DatosSuficientes ? Estadistica.R(pRegresion.Valor("b")) : 0));
            calculo.Pasos.Add(AnalisisRegresion.Paso("calculo.paso.nuevasVentas", "ventas′ = ventas/m²′ × superficie′", "ventas′ = ventas/m²′ × superficie′"));
            calculo.Grafico = new GraficoAnalisis
            {
                Tipo = GraficoAnalisis.DISPERSION,
                ClaveEjeX = "calculo.ejePasos",
                ClaveEjeY = "calculo.ejeCirculacion",
                ClavesColumnas = { "calculo.colPasos", "calculo.colPasosNuevos", "calculo.colCirculacionActual", "calculo.colCirculacionNueva",
                                   "calculo.colVentasM2Nueva", "calculo.colSuperficieNueva", "calculo.colVentasActuales", "calculo.colVentasNuevas" }
            };
            if (pRecta1 != null)
            {
                foreach (PuntoAnalisis p in pPuntosDistancia)
                    calculo.Grafico.Puntos.Add(new PuntoGrafico { X = p.X, Y = p.Y, Etiqueta = p.Etiqueta, Clasificacion = "normal" });
                decimal minimo = pPuntosDistancia.Min(p => p.X), maximo = pPuntosDistancia.Max(p => p.X);
                calculo.Grafico.Linea.Add(new PuntoGrafico { X = minimo, Y = pRecta1.Estimar(minimo) });
                calculo.Grafico.Linea.Add(new PuntoGrafico { X = maximo, Y = pRecta1.Estimar(maximo) });
            }
            return calculo;
        }
        #endregion
    }
}
