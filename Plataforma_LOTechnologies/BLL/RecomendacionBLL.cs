using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    public class RecomendacionBLL
    {
        private RecomendacionDAL recomendacionDAL = new RecomendacionDAL();
        private DigitoVerificador digitos = new DigitoVerificador();

        public const int MAXIMO_POR_ESTADO_STOCK = 5;         // productos que se listan por estado de stock (el resto se resume)

        private const string ALTO = "Alto", MEDIO = "Medio", POSITIVO = "Positivo", BAJO = "Bajo";
        private static readonly CultureInfo ES = new CultureInfo("es-AR");

        // Las recomendaciones de sector salen de los análisis estadísticos del local (lote 18), no de umbrales fijos:
        // - regresión circulación → ventas/m²: residuo estandarizado mayor a +1 o menor a −1;
        // - tendencia semanal: pendiente con |t| ≥ 2;
        // - margen: puntaje z menor a −1 (un desvío por debajo del promedio del local).
        // Cada recomendación guarda de qué análisis salió (Analisis) para abrir su "Ver cálculo".
        public List<RecomendacionBE> GenerarRecomendaciones(int pCodigoLocal, List<IndicadorSectorListado> pIndicadores, List<StockListado> pStock,
                                                            ResultadoAnalisis pRegresion = null, ResultadoAnalisis pTendencia = null)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            var recomendaciones = new List<RecomendacionBE>();
            AgregarRecomendacionesDeRegresion(pCodigoLocal, pIndicadores, pRegresion, recomendaciones);
            AgregarRecomendacionesDeTendencia(pCodigoLocal, pTendencia, recomendaciones);
            AgregarRecomendacionesDeSector(pCodigoLocal, pIndicadores, recomendaciones);
            AgregarRecomendacionesDeStock(pCodigoLocal, pStock, recomendaciones);
            AgregarRecomendacionesDeDatos(pCodigoLocal, pIndicadores, recomendaciones);
            string[] orden = { ALTO, MEDIO, POSITIVO, BAJO };
            return recomendaciones.OrderBy(r => Array.IndexOf(orden, r.Prioridad)).ToList();
        }

        #region Análisis
        // Por encima de la recta: vende más de lo esperado para su tránsito → ganar ubicación (si tiene poco tránsito) o superficie.
        // Por debajo: vende menos de lo esperado para el tránsito que tiene → revisar surtido y exhibición.
        private void AgregarRecomendacionesDeRegresion(int pCodigoLocal, List<IndicadorSectorListado> pIndicadores, ResultadoAnalisis pRegresion, List<RecomendacionBE> pRecomendaciones)
        {
            if (pRegresion == null || !pRegresion.DatosSuficientes) return;
            decimal mediaCirculacion = pIndicadores.Count > 0 ? pIndicadores.Average(i => i.Circulacion) : 0;
            foreach (FilaAnalisis fila in pRegresion.Filas)
            {
                IndicadorSectorListado ind = pIndicadores.FirstOrDefault(i => i.CodigoSector == fila.Codigo);
                if (ind == null || ind.Ventas <= 0) continue;
                decimal real = fila.Valores[1] ?? 0, esperado = fila.Valores[2] ?? 0, z = fila.Valores[4] ?? 0;
                decimal diferencia = Math.Abs(real - esperado);
                RecomendacionBE recomendacion = null;
                if (fila.Clasificacion == "arriba" && ind.Circulacion < mediaCirculacion)
                {
                    recomendacion = Nueva(pCodigoLocal, ind.CodigoSector, null, "Circulación", POSITIVO, "Mover al frente",
                        "recomendacion.moverFrente", $"Acercar {ind.Sector} al frente del local",
                        "recomendacion.regresionFrenteMotivo", "{0} vende {1:$#,##0} por m², {2:$#,##0} más de lo que se espera para su circulación ({3:0.#}%): {4:0.0} desvíos por encima de la recta. Con más tránsito podría vender más.",
                        ind.Sector, real, diferencia, ind.Circulacion, z);
                }
                else if (fila.Clasificacion == "arriba")
                {
                    recomendacion = Nueva(pCodigoLocal, ind.CodigoSector, null, "Superficie", POSITIVO, "Ampliar superficie",
                        "recomendacion.ampliarSuperficie", $"Ampliar la superficie de {ind.Sector}",
                        "recomendacion.regresionSuperficieMotivo", "{0} vende {1:$#,##0} por m², {2:$#,##0} más de lo que se espera para su circulación ({3:0.#}%): {4:0.0} desvíos por encima de la recta. Con más espacio podría vender más.",
                        ind.Sector, real, diferencia, ind.Circulacion, z);
                }
                else if (fila.Clasificacion == "abajo")
                {
                    recomendacion = Nueva(pCodigoLocal, ind.CodigoSector, null, "Ventas", MEDIO, "Reubicar productos destacados",
                        "recomendacion.regresionAbajo", $"Revisar el surtido y la exhibición de {ind.Sector}",
                        "recomendacion.regresionAbajoMotivo", "{0} vende {1:$#,##0} por m², {2:$#,##0} menos de lo que se espera para su circulación ({3:0.#}%): {4:0.0} desvíos por debajo de la recta. Pasa gente, pero compra poco.",
                        ind.Sector, real, diferencia, ind.Circulacion, Math.Abs(z));
                }
                if (recomendacion == null) continue;
                recomendacion.Analisis = ResultadoAnalisis.REGRESION;
                pRecomendaciones.Add(recomendacion);
            }
        }
        // Tendencia del local: solo si la pendiente es distinta de cero con |t| ≥ 2
        private void AgregarRecomendacionesDeTendencia(int pCodigoLocal, ResultadoAnalisis pTendencia, List<RecomendacionBE> pRecomendaciones)
        {
            if (pTendencia == null || !pTendencia.DatosSuficientes) return;
            decimal t = pTendencia.Valor("t"), b = pTendencia.Valor("b"), porcentaje = pTendencia.Valor("porcentaje");
            int semanas = (int)pTendencia.Valor("n");
            RecomendacionBE recomendacion = null;
            if (t <= -Estadistica.CORTE_T)
            {
                recomendacion = Nueva(pCodigoLocal, null, null, "Tendencia", ALTO, null,
                    "recomendacion.tendenciaBaja", "Las ventas del local vienen bajando",
                    "recomendacion.tendenciaBajaMotivo", "En las últimas {0} semanas las ventas caen {1:$#,##0} por semana ({2:0.#}% del promedio semanal), y la caída es clara (t = {3:0.0}).",
                    semanas, Math.Abs(b), Math.Abs(porcentaje), t);
            }
            else if (t >= Estadistica.CORTE_T)
            {
                recomendacion = Nueva(pCodigoLocal, null, null, "Tendencia", POSITIVO, null,
                    "recomendacion.tendenciaAlta", "Las ventas del local vienen subiendo",
                    "recomendacion.tendenciaAltaMotivo", "En las últimas {0} semanas las ventas crecen {1:$#,##0} por semana ({2:0.#}% del promedio semanal), y la suba es clara (t = {3:0.0}). Revisá que el stock acompañe.",
                    semanas, b, porcentaje, t);
            }
            if (recomendacion == null) return;
            recomendacion.Analisis = ResultadoAnalisis.TENDENCIA;
            pRecomendaciones.Add(recomendacion);
        }
        #endregion

        #region Sectores
        private void AgregarRecomendacionesDeSector(int pCodigoLocal, List<IndicadorSectorListado> pIndicadores, List<RecomendacionBE> pRecomendaciones)
        {
            List<decimal> margenes = pIndicadores.Where(i => i.Margen != null).Select(i => i.Margen.Value).ToList();
            decimal mediaMargen = Estadistica.Media(margenes), desvioMargen = Estadistica.Desvio(margenes);
            foreach (var ind in pIndicadores)
            {
                // Margen bajo: un desvío o más por debajo del promedio del local. No se resuelve moviendo el sector, sino revisando precios y costos
                if (desvioMargen > 0 && ind.Margen != null && (ind.Margen.Value - mediaMargen) / desvioMargen <= -Estadistica.CORTE_RESIDUO)
                {
                    pRecomendaciones.Add(Nueva(pCodigoLocal, ind.CodigoSector, null, "Margen", MEDIO, null,
                        "recomendacion.margenBajo", $"Revisar precios y costos de {ind.Sector}",
                        "recomendacion.margenBajoMotivo", "{0} tiene un margen de {1:0.#}%, por debajo del promedio del local ({2:0.#}%).",
                        ind.Sector, ind.Margen.Value, mediaMargen));
                }
                // Sector con mercadería y sin ventas en el período (no hace falta estadística: no vendió nada)
                if (ind.Ventas <= 0 && ind.StockDisponible > 0)
                {
                    pRecomendaciones.Add(Nueva(pCodigoLocal, ind.CodigoSector, null, "Ventas", MEDIO, "Mover al frente",
                        "recomendacion.sinVentas", $"{ind.Sector} no registra ventas",
                        "recomendacion.sinVentasMotivo", "{0} tiene {1} unidades en stock y ninguna venta en el período. Revisá la exhibición o la ubicación del sector.",
                        ind.Sector, ind.StockDisponible));
                }
            }
        }
        #endregion

        #region Stock y datos
        private void AgregarRecomendacionesDeStock(int pCodigoLocal, List<StockListado> pStock, List<RecomendacionBE> pRecomendaciones)
        {
            // Mismos estados que la pestaña "Datos de stock" (según el mínimo y el máximo de cada producto)
            AgregarPorEstado(pCodigoLocal, pStock.Where(s => s.EstadoStock == "Crítico").OrderBy(s => s.Producto).ToList(), ALTO,
                "recomendacion.sinStock", "Sin stock de {0}", "recomendacion.sinStockMotivo", "{0} no tiene unidades disponibles. Reponer cuanto antes.",
                "recomendacion.masSinStock", "Hay {0} productos más sin stock", pRecomendaciones);
            AgregarPorEstado(pCodigoLocal, pStock.Where(s => s.EstadoStock == "Bajo").OrderBy(s => s.CantidadDisponible).ToList(), ALTO,
                "recomendacion.stockBajo", "Stock bajo de {0}", "recomendacion.stockBajoMotivo", "{0} tiene {1} unidades y su mínimo es {2}. Reponer.",
                "recomendacion.masStockBajo", "Hay {0} productos más con stock bajo el mínimo", pRecomendaciones);
            AgregarPorEstado(pCodigoLocal, pStock.Where(s => s.EstadoStock == "Sobrestock").OrderByDescending(s => s.CantidadDisponible).ToList(), MEDIO,
                "recomendacion.sobrestock", "Sobrestock de {0}", "recomendacion.sobrestockMotivo", "{0} tiene {1} unidades y su máximo es {3}. Mercadería inmovilizada: frenar compras o promocionar.",
                "recomendacion.masSobrestock", "Hay {0} productos más con sobrestock", pRecomendaciones);
        }
        private void AgregarPorEstado(int pCodigoLocal, List<StockListado> pProductos, string pPrioridad, string pClave, string pTexto, string pClaveMotivo, string pTextoMotivo,
                                      string pClaveResumen, string pTextoResumen, List<RecomendacionBE> pRecomendaciones)
        {
            foreach (StockListado stock in pProductos.Take(MAXIMO_POR_ESTADO_STOCK))
            {
                pRecomendaciones.Add(Nueva(pCodigoLocal, null, stock.CodigoProducto, "Stock", pPrioridad, null, pClave, string.Format(ES, pTexto, stock.Producto),
                    pClaveMotivo, pTextoMotivo, stock.Producto, stock.CantidadDisponible, stock.Minimo ?? 0, stock.Maximo ?? 0));
            }
            int resto = pProductos.Count - MAXIMO_POR_ESTADO_STOCK;
            if (resto > 0)
            {
                pRecomendaciones.Add(Nueva(pCodigoLocal, null, null, "Stock", pPrioridad, null, pClaveResumen, string.Format(ES, pTextoResumen, resto),
                    "recomendacion.verStock", "Detalle en Stock y ventas > Datos de stock.", resto));
            }
        }

        // Datos que faltan para que los indicadores estén completos
        private void AgregarRecomendacionesDeDatos(int pCodigoLocal, List<IndicadorSectorListado> pIndicadores, List<RecomendacionBE> pRecomendaciones)
        {
            int sinSuperficie = pIndicadores.Count(i => i.Superficie == null || i.Superficie <= 0);
            if (sinSuperficie > 0)
            {
                pRecomendaciones.Add(Nueva(pCodigoLocal, null, null, "Datos", BAJO, null,
                    "recomendacion.faltaSuperficie", $"Cargar la superficie de {sinSuperficie} sectores",
                    "recomendacion.faltaSuperficieMotivo", "Sin la superficie (m²) no se calculan las ventas por m² ni las recomendaciones de espacio de esos sectores. Se carga en Layout y sectores.",
                    sinSuperficie));
            }
            if (pIndicadores.Any(i => i.Ventas > 0) && pIndicadores.All(i => i.Margen == null))
            {
                pRecomendaciones.Add(Nueva(pCodigoLocal, null, null, "Datos", BAJO, null,
                    "recomendacion.faltaCosto", "Cargar el costo de los productos",
                    "recomendacion.faltaCostoMotivo", "Sin el costo unitario no se calcula el margen. Se carga en Productos y categorías."));
            }
        }
        private static RecomendacionBE Nueva(int pCodigoLocal, int? pCodigoSector, int? pCodigoProducto, string pTipo, string pPrioridad, string pAccion,
                                             string pClaveDescripcion, string pDescripcion, string pClaveMotivo, string pTextoMotivo, params object[] pParametros)
        {
            return new RecomendacionBE
            {
                CodigoLocal = pCodigoLocal,
                CodigoSector = pCodigoSector,
                CodigoProducto = pCodigoProducto,
                Descripcion = pDescripcion,
                Motivo = string.Format(ES, pTextoMotivo, pParametros),
                ClaveDescripcion = pClaveDescripcion,
                ClaveMotivo = pClaveMotivo,
                Parametros = pParametros,
                Prioridad = pPrioridad,
                TipoRecomendacion = pTipo,
                AccionEscenario = pAccion,
                Estado = "Pendiente",
                FechaGeneracion = DateTime.Now
            };
        }
        #endregion

        // Las recomendaciones pendientes del local se REEMPLAZAN por las nuevas, y solo si cambiaron
        public void GuardarRecomendaciones(int pCodigoLocal, List<RecomendacionBE> pRecomendaciones)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            Func<RecomendacionBE, string> clave = r => $"{r.TipoRecomendacion}|{r.CodigoSector}|{r.CodigoProducto}|{r.Prioridad}|{r.Descripcion}";
            List<string> actuales = recomendacionDAL.ObtenerPendientes(pCodigoLocal).Select(clave).OrderBy(c => c).ToList();
            List<string> nuevas = pRecomendaciones.Select(clave).OrderBy(c => c).ToList();
            if (!actuales.SequenceEqual(nuevas))
            {
                if (recomendacionDAL.EliminarPendientes(pCodigoLocal) > 0) digitos.ActualizarDigitoVertical("Recomendacion");
                var codigos = new List<object>();
                foreach (var rec in pRecomendaciones)
                {
                    codigos.Add(recomendacionDAL.AgregarRecomendacion(rec));
                }
                if (codigos.Count > 0) digitos.ActualizarDigitoFilas("Recomendacion", codigos);
            }
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}", "Visualizar indicadores y recomendaciones", "Reportes", 3);
        }
    }
}
