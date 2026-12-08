using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;
using DAL;

namespace BLL
{
    public class AnalisisProductoBLL
    {
        // Las oportunidades salen de la curva ABC (AnalisisPareto), de los cuartiles de la cobertura de stock y del puntaje z
        // de la circulación del sector (lote 18): no hay porcentajes ni días elegidos a mano.
        private AnalisisProductoDAL analisisDAL = new AnalisisProductoDAL();
        private SectorBLL sectorBLL = new SectorBLL();

        public List<ProductoAnalisisListado> DetectarOportunidades(int pCodigoLocal, DateTime pDesde, DateTime pHasta)
        {
            ResultadoAnalisis pareto;
            return DetectarOportunidades(pCodigoLocal, pDesde, pHasta, out pareto);
        }
        public List<ProductoAnalisisListado> DetectarOportunidades(int pCodigoLocal, DateTime pDesde, DateTime pHasta, out ResultadoAnalisis pPareto)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            if (pHasta.Date > DateTime.Today) pHasta = DateTime.Today;
            int dias = Math.Max(1, (pHasta.Date - pDesde.Date).Days + 1);
            List<ProductoMetrica> metricas = analisisDAL.ObtenerMetricasPorLocal(pCodigoLocal, pDesde, pHasta);
            List<SectorListado> sectores = sectorBLL.ObtenerSectoresPorLocal(pCodigoLocal);
            List<decimal> circulaciones = sectores.Select(s => s.Circulacion ?? 0).ToList();
            decimal mediaCirculacion = Estadistica.Media(circulaciones), desvioCirculacion = Estadistica.Desvio(circulaciones);
            Func<decimal, decimal> zCirculacion = c => desvioCirculacion > 0 ? (c - mediaCirculacion) / desvioCirculacion : 0;

            // Curva ABC con la cobertura de cada producto (Strategy: AnalisisPareto)
            var datos = new DatosAnalisis();
            foreach (ProductoMetrica m in metricas)
            {
                decimal? cobertura = Cobertura(m, dias);
                datos.Puntos.Add(new PuntoAnalisis { Codigo = m.CodigoProducto, Etiqueta = $"PROD-{m.NumeroSerie:D3} {m.NombreProducto}", Y = m.Importe, X = cobertura ?? -1 });
            }
            pPareto = new IndicadorBLL().Analizar(new AnalisisPareto(), datos);
            Dictionary<int, string> clases = pPareto.Filas.ToDictionary(f => f.Codigo, f => f.Clasificacion);
            bool hayCuartiles = pPareto.DatosSuficientes && pPareto.Valor("hayCuartiles") == 1;
            decimal q1 = pPareto.Valor("q1"), q3 = pPareto.Valor("q3");

            var resultado = new List<ProductoAnalisisListado>();
            foreach (ProductoMetrica m in metricas)
            {
                int cantidadAntes = resultado.Count;
                string clase;
                if (!clases.TryGetValue(m.CodigoProducto, out clase)) clase = "C"; // sin ventas
                bool ubicado = m.CodigoSectorActual != null;
                decimal z = ubicado && sectores.Count >= 2 ? zCirculacion(m.CirculacionActual) : 0;
                bool circulacionBaja = ubicado && z <= -IndicadorBLL.CORTE_INDICE;
                bool circulacionAlta = ubicado && z >= IndicadorBLL.CORTE_INDICE;
                decimal? cobertura = Cobertura(m, dias);

                // Riesgo de quiebre: se vende y no hay stock, o es un producto A con cobertura en el cuartil más bajo
                if (m.Ventas > 0 && m.Stock <= 0)
                {
                    resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_RIESGO_QUIEBRE, "Alta", null, null,
                        "analisis.motivoSinStock", m.Ventas));
                }
                else if (clase == "A" && hayCuartiles && cobertura < q1)
                {
                    resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_RIESGO_QUIEBRE, "Alta", null, null,
                        "analisis.motivoQuiebre", m.Stock, cobertura.Value, q1));
                }
                // Exceso: producto C con cobertura en el cuartil más alto
                if (clase == "C" && hayCuartiles && m.Ventas > 0 && cobertura > q3)
                {
                    resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_COBERTURA_EXCESIVA, "Baja", null, null,
                        "analisis.motivoCoberturaExcesiva", m.Stock, cobertura.Value, q3));
                }
                // Sin ubicar con ventas
                if (!ubicado && m.Ventas > 0)
                {
                    resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_SIN_UBICAR, "Media", null, null,
                        "analisis.motivoSinUbicar", m.Ventas, m.Importe));
                }
                // Estrella escondida: producto A en un sector de circulación baja (puntaje z ≤ −0,5)
                if (clase == "A" && circulacionBaja && m.Stock > 0)
                {
                    SectorListado destino = BuscarSectorCompatible(m, sectores, metricas);
                    if (destino != null)
                    {
                        bool destinoAlto = zCirculacion(destino.Circulacion ?? 0) >= IndicadorBLL.CORTE_INDICE;
                        resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_ESTRELLA, destinoAlto ? "Alta" : "Media",
                            destino, "Reubicar productos destacados",
                            "analisis.motivoEstrella", m.CirculacionActual, destino.Nombre, destino.Circulacion ?? 0));
                    }
                    else
                    {
                        // Ningún sector compatible tiene más tránsito: se sugiere acercar su propio sector al frente
                        SectorListado propio = sectores.FirstOrDefault(s => s.CodigoSector == m.CodigoSectorActual);
                        resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_ESTRELLA, "Media", propio, "Mover al frente",
                            "analisis.motivoEstrellaFrente", m.CirculacionActual, m.NombreSectorActual));
                    }
                }
                // Sin ventas en el período y con stock
                if (m.Ventas == 0 && m.Stock > 0)
                {
                    if (circulacionAlta)
                    {
                        resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_LUGAR_PRIVILEGIADO, "Media", null, null,
                            "analisis.motivoLugarSinVentas", m.CirculacionActual, m.Stock));
                    }
                    else
                    {
                        resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_SIN_MOVIMIENTO, "Baja", null, null,
                            "analisis.motivoSinMovimiento", m.Stock, dias));
                    }
                }
                // Ocupa lugar privilegiado: producto C en un sector de circulación alta (puntaje z ≥ +0,5)
                else if (clase == "C" && circulacionAlta && m.Ventas > 0)
                {
                    resultado.Add(Nueva(m, clase, cobertura, ProductoAnalisisListado.TIPO_LUGAR_PRIVILEGIADO, "Media", null, null,
                        "analisis.motivoLugarPrivilegiado", m.CirculacionActual, mediaCirculacion));
                }
                if (resultado.Count == cantidadAntes)
                {
                    resultado.Add(Nueva(m, clase, cobertura, null, "", null, null, null));
                }
            }
            string[] orden = { "Alta", "Media", "Baja", "" };
            return resultado.OrderBy(r => Array.IndexOf(orden, r.Prioridad)).ThenByDescending(r => r.Importe).ToList();
        }
        // Días que dura el stock al ritmo de venta del período (null = no vendió)
        private static decimal? Cobertura(ProductoMetrica pMetrica, int pDias)
        {
            return pMetrica.Ventas > 0 ? Math.Round(Math.Max(0, pMetrica.Stock) / (pMetrica.Ventas / (decimal)pDias), 0) : (decimal?)null;
        }
        // Otro sector compatible (del mismo tipo o donde ya hay productos de la categoría) con más circulación que el actual
        private static SectorListado BuscarSectorCompatible(ProductoMetrica pProducto, List<SectorListado> pSectores, List<ProductoMetrica> pMetricas)
        {
            SectorListado actual = pSectores.FirstOrDefault(s => s.CodigoSector == pProducto.CodigoSectorActual);
            HashSet<int> sectoresDeLaCategoria = new HashSet<int>(pMetricas
                .Where(x => x.CodigoSectorActual != null && x.NombreCategoria == pProducto.NombreCategoria)
                .Select(x => x.CodigoSectorActual.Value));
            return pSectores.Where(s => s.CodigoSector != pProducto.CodigoSectorActual && s.Estado)
                .Where(s => (actual != null && !string.IsNullOrEmpty(s.Tipo) && s.Tipo != "Otro" && s.Tipo == actual.Tipo) || sectoresDeLaCategoria.Contains(s.CodigoSector))
                .Where(s => (s.Circulacion ?? 0) > pProducto.CirculacionActual).OrderByDescending(s => s.Circulacion ?? 0).FirstOrDefault();
        }
        private static ProductoAnalisisListado Nueva(ProductoMetrica pMetrica, string pClase, decimal? pCobertura, string pTipo, string pPrioridad, SectorListado pSectorSugerido, string pAccion, string pClaveMotivo, params object[] pParametros)
        {
            return new ProductoAnalisisListado
            {
                CodigoProducto = pMetrica.CodigoProducto,
                CodigoInterno = $"PROD-{pMetrica.NumeroSerie:D3}",
                NombreProducto = pMetrica.NombreProducto,
                NombreCategoria = pMetrica.NombreCategoria,
                CodigoSectorActual = pMetrica.CodigoSectorActual,
                SectorActual = pMetrica.NombreSectorActual,
                CodigoSectorSugerido = pSectorSugerido?.CodigoSector,
                SectorSugerido = pSectorSugerido?.Nombre,
                Ventas = pMetrica.Ventas,
                Importe = pMetrica.Importe,
                Margen = pMetrica.Costo != null && pMetrica.Importe > 0 ? Math.Round((pMetrica.Importe - pMetrica.Ventas * pMetrica.Costo.Value) / pMetrica.Importe * 100, 1) : (decimal?)null,
                Stock = pMetrica.Stock,
                CoberturaDias = pCobertura,
                ClaseABC = pClase,
                Circulacion = pMetrica.CirculacionActual,
                Tipo = pTipo,
                Prioridad = pPrioridad,
                ClaveMotivo = pClaveMotivo,
                Parametros = pParametros ?? new object[0],
                AccionEscenario = pAccion
            };
        }
    }
}
