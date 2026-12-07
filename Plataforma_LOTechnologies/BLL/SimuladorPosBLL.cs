using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    /// <summary>
    /// Sistema de punto de venta simulado (pantalla Integración). Genera los datos que mandaría el sistema del cliente,
    /// en el mismo XML que valida el web service:
    /// - Ventas: tickets por hora con picos al mediodía y a la tarde; cada ticket lleva productos elegidos según su
    ///   popularidad (lo vendido en los últimos 90 días) y la atracción de su sector.
    /// - Stock: el saldo al cierre: stock actual menos lo vendido, con reposición cuando baja del mínimo.
    /// - Conteos: personas por hora en la entrada y en cada sector. La parte que llega a cada sector depende de su
    ///   distancia a la entrada en el plano dibujado (o de su ubicación si no hay plano), más una variación al azar.
    /// </summary>
    public class SimuladorPosBLL
    {
        public const int MAXIMO_TICKETS_POR_DIA = 2000;
        private const int HORA_APERTURA = 9;
        // Peso de cada hora de 9 a 21: picos de 12 a 14 y de 18 a 20
        private static readonly double[] PESO_HORA = { 3, 4, 5, 7, 8, 6, 4, 4, 5, 7, 8, 6, 3 };
        private const double CONVERSION_MINIMA = 0.28; // tickets / personas que entran
        private const double CONVERSION_MAXIMA = 0.40;

        private IntegracionDAL integracionDAL = new IntegracionDAL();
        private SectorDAL sectorDAL = new SectorDAL();
        private Random azar;

        public SimulacionPos Generar(OpcionesSimulacion pOpciones)
        {
            int codigoEmpresa = ControlAcceso.Validar(EntidadEmpresa.Local, pOpciones.CodigoLocal);
            Validar(pOpciones);
            azar = new Random(pOpciones.Semilla ?? Environment.TickCount);

            List<SectorListado> sectores = sectorDAL.ObtenerSectoresPorLocal(pOpciones.CodigoLocal).Where(s => s.Estado).ToList();
            Dictionary<int, double> atraccion = CalcularAtraccion(pOpciones.CodigoLocal, sectores);
            List<ProductoSimulacion> productos = integracionDAL.ObtenerProductosParaSimular(codigoEmpresa, pOpciones.CodigoLocal);
            // Si hay productos ubicados en el local, se venden esos; si no, cualquiera de la empresa
            List<ProductoSimulacion> vendibles = productos.Where(p => p.CodigoSector != null && atraccion.ContainsKey(p.CodigoSector.Value)).ToList();
            if (vendibles.Count == 0) vendibles = productos;
            if ((pOpciones.EnviarVentas || pOpciones.EnviarStock) && vendibles.Count == 0) throw new ExcepcionTraducible("simulador.errSinProductos");
            if (pOpciones.EnviarConteos && sectores.Count == 0) throw new ExcepcionTraducible("simulador.errSinSectores");
            return Armar(pOpciones, sectores, atraccion, vendibles);
        }

        // Genera los XML con los datos del local ya leídos (separado de Generar para poder probarlo sin base de datos)
        public SimulacionPos Armar(OpcionesSimulacion pOpciones, List<SectorListado> sectores, Dictionary<int, double> atraccion, List<ProductoSimulacion> vendibles)
        {
            if (azar == null) azar = new Random(pOpciones.Semilla ?? Environment.TickCount);
            var simulacion = new SimulacionPos { CodigoLocal = pOpciones.CodigoLocal };
            var vendido = new Dictionary<Tuple<DateTime, int>, int>(); // (día, producto) -> unidades
            var conteos = new List<ConteoBE>();
            double[] pesosProducto = vendibles.Select(p => (p.VendidoHistorico + 5.0) * Atraccion(atraccion, p.CodigoSector)).ToArray();

            foreach (Tramo tramo in ArmarTramos(pOpciones))
            {
                int tickets = Redondear(tramo.TicketsEsperados * Variar(0.85, 1.15));
                simulacion.Tickets += tickets;
                for (int t = 0; t < tickets; t++)
                {
                    int lineas = Elegir(new[] { 45.0, 30, 15, 10 }) + 1;
                    for (int l = 0; l < lineas; l++)
                    {
                        ProductoSimulacion producto = vendibles[Elegir(pesosProducto)];
                        int unidades = Elegir(new[] { 80.0, 15, 5 }) + 1;
                        var clave = Tuple.Create(tramo.Inicio.Date, producto.CodigoProducto);
                        int previas;
                        vendido.TryGetValue(clave, out previas);
                        vendido[clave] = previas + unidades;
                    }
                }
                if (pOpciones.EnviarConteos)
                {
                    // Personas que entraron: tickets ÷ conversión (con algo de gente aunque no compre nadie)
                    int entrada = Redondear(tickets / Variar(CONVERSION_MINIMA, CONVERSION_MAXIMA)) + azar.Next(0, 3);
                    conteos.Add(new ConteoBE { CodigoLocal = pOpciones.CodigoLocal, CodigoSector = null, FechaHora = tramo.Marca, Personas = entrada });
                    foreach (SectorListado sector in sectores)
                    {
                        double parte = Math.Min(0.98, atraccion[sector.CodigoSector] * Variar(0.88, 1.12));
                        conteos.Add(new ConteoBE { CodigoLocal = pOpciones.CodigoLocal, CodigoSector = sector.CodigoSector, FechaHora = tramo.Marca, Personas = Redondear(entrada * parte) });
                    }
                }
            }

            if (pOpciones.EnviarVentas)
            {
                var porProducto = vendibles.ToDictionary(p => p.CodigoProducto);
                var raiz = Raiz("Ventas", pOpciones.CodigoLocal);
                foreach (var venta in vendido.OrderBy(v => v.Key.Item1).ThenBy(v => porProducto[v.Key.Item2].NumeroSerie))
                {
                    ProductoSimulacion producto = porProducto[venta.Key.Item2];
                    raiz.Add(new XElement("Venta",
                        new XAttribute("codigo", CodigoInterno(producto)),
                        new XAttribute("fecha", venta.Key.Item1.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                        new XAttribute("cantidad", venta.Value),
                        new XAttribute("importe", Math.Round(producto.Precio * venta.Value, 2).ToString("0.00", CultureInfo.InvariantCulture))));
                }
                simulacion.RegistrosVentas = vendido.Count;
                simulacion.XmlVentas = Documento(raiz);
            }
            if (pOpciones.EnviarStock)
            {
                var raiz = Raiz("Stock", pOpciones.CodigoLocal);
                foreach (ProductoSimulacion producto in vendibles.Where(p => p.StockActual != null).OrderBy(p => p.NumeroSerie))
                {
                    var atributos = new List<XAttribute>
                    {
                        new XAttribute("codigo", CodigoInterno(producto)),
                        new XAttribute("cantidad", SaldoAlCierre(producto, vendido, pOpciones))
                    };
                    if (producto.Minimo != null) atributos.Add(new XAttribute("minimo", producto.Minimo.Value));
                    if (producto.Maximo != null) atributos.Add(new XAttribute("maximo", producto.Maximo.Value));
                    raiz.Add(new XElement("Producto", atributos));
                    simulacion.RegistrosStock++;
                }
                // Sin stock cargado en el local no hay saldo que mandar
                simulacion.XmlStock = simulacion.RegistrosStock > 0 ? Documento(raiz) : null;
            }
            if (pOpciones.EnviarConteos)
            {
                var raiz = Raiz("Conteos", pOpciones.CodigoLocal);
                foreach (ConteoBE conteo in conteos)
                {
                    var elemento = new XElement("Conteo");
                    if (conteo.CodigoSector != null) elemento.Add(new XAttribute("sector", conteo.CodigoSector.Value));
                    elemento.Add(new XAttribute("fechaHora", conteo.FechaHora.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)));
                    elemento.Add(new XAttribute("personas", conteo.Personas));
                    raiz.Add(elemento);
                }
                simulacion.RegistrosConteos = conteos.Count;
                simulacion.XmlConteos = Documento(raiz);
            }
            return simulacion;
        }

        private static void Validar(OpcionesSimulacion pOpciones)
        {
            if (!pOpciones.EnviarVentas && !pOpciones.EnviarStock && !pOpciones.EnviarConteos) throw new ExcepcionTraducible("simulador.errNadaQueEnviar");
            if (pOpciones.TicketsPorDia < 1 || pOpciones.TicketsPorDia > MAXIMO_TICKETS_POR_DIA) throw new ExcepcionTraducible("simulador.errTickets", MAXIMO_TICKETS_POR_DIA);
            if (pOpciones.TramoEnVivo != null) return;
            if (pOpciones.Desde.Date > pOpciones.Hasta.Date) throw new ExcepcionTraducible("simulador.errPeriodo");
            if (pOpciones.Hasta.Date > DateTime.Today) throw new ExcepcionTraducible("simulador.errFuturo");
            if ((pOpciones.Hasta.Date - pOpciones.Desde.Date).TotalDays + 1 > OpcionesSimulacion.MAXIMO_DIAS)
                throw new ExcepcionTraducible("simulador.errDias", OpcionesSimulacion.MAXIMO_DIAS);
        }

        #region Tramos de tiempo
        private class Tramo
        {
            public DateTime Inicio;           // día del tramo (para las ventas)
            public DateTime Marca;            // fecha y hora del conteo
            public double TicketsEsperados;
        }
        // Período: una hora por tramo, de 9 a 21, cada día. En vivo: un solo tramo de 10 minutos que termina ahora.
        private static IEnumerable<Tramo> ArmarTramos(OpcionesSimulacion pOpciones)
        {
            double totalPesos = PESO_HORA.Sum();
            if (pOpciones.TramoEnVivo != null)
            {
                DateTime ahora = pOpciones.TramoEnVivo.Value;
                int indice = ahora.Hour - HORA_APERTURA;
                // Fuera del horario se usa una hora promedio, para que la demo funcione a cualquier hora
                double peso = indice >= 0 && indice < PESO_HORA.Length ? PESO_HORA[indice] : PESO_HORA.Average();
                yield return new Tramo
                {
                    Inicio = ahora.Date,
                    Marca = new DateTime(ahora.Year, ahora.Month, ahora.Day, ahora.Hour, ahora.Minute, 0),
                    TicketsEsperados = pOpciones.TicketsPorDia * FactorDia(ahora) * peso / totalPesos / 6
                };
                yield break;
            }
            for (DateTime dia = pOpciones.Desde.Date; dia <= pOpciones.Hasta.Date; dia = dia.AddDays(1))
            {
                for (int h = 0; h < PESO_HORA.Length; h++)
                {
                    DateTime marca = dia.AddHours(HORA_APERTURA + h);
                    if (marca > DateTime.Now) yield break; // hoy: solo las horas que ya pasaron
                    yield return new Tramo
                    {
                        Inicio = dia,
                        Marca = marca,
                        TicketsEsperados = pOpciones.TicketsPorDia * FactorDia(dia) * PESO_HORA[h] / totalPesos
                    };
                }
            }
        }
        // Más movimiento el fin de semana
        private static double FactorDia(DateTime pDia)
        {
            if (pDia.DayOfWeek == DayOfWeek.Saturday) return 1.3;
            if (pDia.DayOfWeek == DayOfWeek.Sunday) return 1.1;
            return 1.0;
        }
        #endregion

        #region Atracción de cada sector
        // Parte de las personas que entran y pasan por el sector (0,25 a 0,95)
        private Dictionary<int, double> CalcularAtraccion(int pCodigoLocal, List<SectorListado> pSectores)
        {
            Dictionary<int, MetricaSectorPlano> metricas = new Dictionary<int, MetricaSectorPlano>();
            LayoutBE vigente = new LayoutDAL().ObtenerLayoutVigente(pCodigoLocal);
            PlanoLocal plano = vigente == null ? null : new PlanoDAL().ObtenerPlano(vigente.CodigoLayout);
            if (plano != null) metricas = GeometriaPlano.CalcularMetricas(plano);
            var atraccion = new Dictionary<int, double>();
            foreach (SectorListado sector in pSectores)
            {
                MetricaSectorPlano metrica;
                if (metricas.TryGetValue(sector.CodigoSector, out metrica) && metrica.PasosDesdeEntrada != null)
                {
                    // Cada paso más lejos de la entrada, un 6 % menos de personas
                    atraccion[sector.CodigoSector] = Math.Max(0.25, Math.Min(0.95, 0.95 - 0.06 * (metrica.PasosDesdeEntrada.Value - 1)));
                }
                else
                {
                    string ubicacion = sector.Ubicacion ?? "";
                    atraccion[sector.CodigoSector] = ubicacion.StartsWith("Frente") ? 0.8 : ubicacion.StartsWith("Centro") ? 0.6 : ubicacion.StartsWith("Fondo") ? 0.45 : 0.55;
                }
            }
            return atraccion;
        }
        private static double Atraccion(Dictionary<int, double> pAtraccion, int? pCodigoSector)
        {
            double valor;
            return pCodigoSector != null && pAtraccion.TryGetValue(pCodigoSector.Value, out valor) ? valor : 0.5;
        }
        #endregion

        // Stock actual menos lo vendido en cada día; si baja del mínimo se repone hasta el máximo
        private static int SaldoAlCierre(ProductoSimulacion pProducto, Dictionary<Tuple<DateTime, int>, int> pVendido, OpcionesSimulacion pOpciones)
        {
            int saldo = pProducto.StockActual ?? 0;
            int minimo = pProducto.Minimo ?? 0;
            int reposicion = pProducto.Maximo ?? Math.Max(minimo * 3, 50);
            foreach (var dia in pVendido.Where(v => v.Key.Item2 == pProducto.CodigoProducto).OrderBy(v => v.Key.Item1))
            {
                saldo = Math.Max(0, saldo - dia.Value);
                if (saldo < minimo || saldo == 0) saldo = Math.Max(saldo, reposicion);
            }
            return saldo;
        }

        #region Auxiliares
        private static XElement Raiz(string pNombre, int pCodigoLocal)
        {
            return new XElement(pNombre,
                new XAttribute("codigoLocal", pCodigoLocal),
                new XAttribute("generado", DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)));
        }
        private static string Documento(XElement pRaiz)
        {
            return new XDeclaration("1.0", "utf-8", null) + Environment.NewLine + pRaiz.ToString();
        }
        private static string CodigoInterno(ProductoSimulacion pProducto)
        {
            return "PROD-" + pProducto.NumeroSerie.ToString("000", CultureInfo.InvariantCulture);
        }
        private double Variar(double pMinimo, double pMaximo)
        {
            return pMinimo + azar.NextDouble() * (pMaximo - pMinimo);
        }
        // Redondeo al azar: 2,3 da 2 el 70 % de las veces y 3 el 30 %, así los tramos chicos no quedan siempre en cero
        private int Redondear(double pValor)
        {
            int entero = (int)Math.Floor(pValor);
            return entero + (azar.NextDouble() < pValor - entero ? 1 : 0);
        }
        private int Elegir(double[] pPesos)
        {
            double total = pPesos.Sum();
            double punto = azar.NextDouble() * total;
            for (int i = 0; i < pPesos.Length; i++)
            {
                punto -= pPesos[i];
                if (punto < 0) return i;
            }
            return pPesos.Length - 1;
        }
        #endregion
    }
}
