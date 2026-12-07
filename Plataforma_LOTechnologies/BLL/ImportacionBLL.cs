using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    /// <summary>
    /// Importación de ventas y stock desde archivos, y de ventas, stock y conteos desde la integración (IntegracionBLL).
    /// Patrón Strategy — rol: CONTEXTO. Elige el lector (ILectorDatos) según la extensión del archivo
    /// y trabaja con las filas que devuelve, sin saber si venían de un CSV, un Excel o un XML.
    /// </summary>
    public class ImportacionBLL
    {
        #region Strategy — Contexto: estrategias de lectura disponibles
        // Para aceptar un formato nuevo alcanza con agregar su lector a esta lista
        private static readonly List<ILectorDatos> LECTORES = new List<ILectorDatos>
        {
            new LectorCsv(),
            new LectorExcel(),
            new LectorXml()
        };
        private static ILectorDatos ElegirLector(string pNombreArchivo)
        {
            string extension = Path.GetExtension(pNombreArchivo ?? "").ToLowerInvariant();
            return LECTORES.FirstOrDefault(l => l.Extension == extension);
        }
        public static string ExtensionesAceptadas
        {
            get { return string.Join(",", LECTORES.Select(l => l.Extension)); }
        }
        #endregion

        public const int MAXIMO_FILAS = 5000;
        public const int MAXIMO_BYTES = 2 * 1024 * 1024;

        private const string COL_CODIGO = "codigo";
        private const string COL_FECHA = "fecha";
        private const string COL_CANTIDAD = "cantidad";
        private const string COL_IMPORTE = "importe";
        private const string COL_MINIMO = "minimo";
        private const string COL_MAXIMO = "maximo";
        private const string COL_SECTOR = "sector";
        private const string COL_FECHAHORA = "fechahora";
        private const string COL_PERSONAS = "personas";
        private const int ERRORES_GUARDADOS = 50; // de un lote de la integración se guardan los primeros errores

        // Nombres aceptados para cada columna del encabezado (sin tildes, espacios ni mayúsculas)
        private static readonly Dictionary<string, string[]> ALIAS_COLUMNAS = new Dictionary<string, string[]>
        {
            { COL_CODIGO,   new[] { "codigo", "codigoproducto", "producto", "sku", "code", "productcode" } },
            { COL_FECHA,    new[] { "fecha", "fechaventa", "date" } },
            { COL_CANTIDAD, new[] { "cantidad", "unidades", "quantity", "qty" } },
            { COL_IMPORTE,  new[] { "importe", "importetotal", "monto", "total", "amount" } },
            { COL_MINIMO,   new[] { "minimo", "stockminimo", "min" } },
            { COL_MAXIMO,   new[] { "maximo", "stockmaximo", "max" } },
            { COL_SECTOR,   new[] { "sector", "codigosector" } },
            { COL_FECHAHORA, new[] { "fechahora", "datetime" } },
            { COL_PERSONAS, new[] { "personas", "people", "visitantes" } }
        };
        private static readonly string[] FORMATOS_FECHA =
        {
            "yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy",
            "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm", "yyyy-MM-ddTHH:mm:ss"
        };

        private ImportacionDAL importacionDAL = new ImportacionDAL();
        private DigitoVerificador digitos = new DigitoVerificador();

        public List<ImportacionBE> ObtenerImportacionesPorLocal(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            return importacionDAL.ObtenerImportacionesPorLocal(pCodigoLocal, 30);
        }

        public ResultadoImportacion Importar(int pCodigoLocal, string pTipo, string pNombreArchivo, Stream pArchivo)
        {
            int codigoEmpresa = ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            var resultado = new ResultadoImportacion();
            bool esVenta = pTipo == ImportacionBE.TIPO_VENTA;
            if (!esVenta && pTipo != ImportacionBE.TIPO_STOCK)
            {
                resultado.Errores.Add(new ErrorImportacion(0, "importar.errFormato")); // los conteos solo llegan por la integración
                return resultado;
            }

            List<string[]> filas = LeerArchivo(pNombreArchivo, pArchivo, pTipo, resultado);
            if (filas == null) return resultado;

            Usuario usuario = Sesion.Instancia.Usuario;
            var importacion = new ImportacionBE
            {
                CodigoLocal = pCodigoLocal,
                Tipo = pTipo,
                NombreArchivo = Path.GetFileName(pNombreArchivo),
                Usuario = $"{usuario.Nombre} {usuario.Apellido}"
            };
            Procesar(codigoEmpresa, importacion, filas, false, resultado);
            if (resultado.CodigoImportacion > 0)
            {
                SucesoServicio.Instancia.RegistrarSuceso(importacion.Usuario,
                    $"Importar datos de {(esVenta ? "ventas" : "stock")} ({importacion.CantidadFilas} filas, {importacion.NombreArchivo})", "Gestión operaciones", 2);
            }
            return resultado;
        }

        // Valida las filas leídas (la primera es el encabezado) y guarda las correctas.
        // pParcial = false (archivos): si una fila tiene error no se guarda ninguna.
        // pParcial = true (integración): se guardan las filas correctas y las demás se cuentan como rechazadas.
        // No usa la sesión: la integración llega sin usuario conectado (la empresa ya viene validada).
        internal void Procesar(int pCodigoEmpresa, ImportacionBE pImportacion, List<string[]> pFilas, bool pParcial, ResultadoImportacion pResultado)
        {
            string tipo = pImportacion.Tipo;
            bool esVenta = tipo == ImportacionBE.TIPO_VENTA;
            bool esConteo = tipo == ImportacionBE.TIPO_CONTEO;
            int codigoLocal = pImportacion.CodigoLocal;
            var resultado = pResultado;
            List<string[]> filas = pFilas;

            Dictionary<string, int> columnas = MapearColumnas(filas[0]);
            string[] obligatorias = esVenta ? new[] { COL_CODIGO, COL_FECHA, COL_CANTIDAD }
                                  : esConteo ? new[] { COL_FECHAHORA, COL_PERSONAS }
                                  : new[] { COL_CODIGO, COL_CANTIDAD };
            foreach (string columna in obligatorias.Where(c => !columnas.ContainsKey(c)))
            {
                resultado.Errores.Add(new ErrorImportacion(1, "importar.errFaltaColumna", columna));
            }
            if (resultado.Errores.Count > 0) return;

            Dictionary<int, ProductoImportable> productos = esConteo ? new Dictionary<int, ProductoImportable>()
                                                                     : importacionDAL.ObtenerProductosImportables(pCodigoEmpresa, codigoLocal);
            HashSet<int> sectoresDelLocal = esConteo ? new HashSet<int>(new SectorDAL().ObtenerSectoresPorLocal(codigoLocal).Select(s => s.CodigoSector))
                                                     : new HashSet<int>();
            var ventas = new List<VentaBE>();
            var stocks = new List<StockBE>();
            var conteos = new List<ConteoBE>();
            var filaDeProducto = new Dictionary<int, int>(); // stock: un producto no puede venir dos veces
            for (int i = 1; i < filas.Count; i++)
            {
                int numeroFila = i + 1;
                string[] fila = filas[i];
                if (esConteo)
                {
                    ConteoBE conteo = LeerConteo(fila, columnas, sectoresDelLocal, codigoLocal, numeroFila, resultado);
                    if (conteo != null) conteos.Add(conteo);
                    continue;
                }
                ProductoImportable producto = LeerProducto(Celda(fila, columnas, COL_CODIGO), productos, numeroFila, resultado);
                if (esVenta)
                {
                    VentaBE venta = LeerVenta(fila, columnas, producto, codigoLocal, numeroFila, resultado);
                    if (venta != null)
                    {
                        ventas.Add(venta);
                        if (!producto.UbicadoEnLocal) resultado.FilasSinUbicar++;
                    }
                }
                else
                {
                    StockBE stock = LeerStock(fila, columnas, producto, codigoLocal, numeroFila, resultado);
                    if (stock != null)
                    {
                        int filaAnterior;
                        if (filaDeProducto.TryGetValue(stock.CodigoProducto, out filaAnterior))
                        {
                            resultado.Errores.Add(new ErrorImportacion(numeroFila, "importar.errProductoRepetido", Celda(fila, columnas, COL_CODIGO), filaAnterior));
                            continue;
                        }
                        filaDeProducto[stock.CodigoProducto] = numeroFila;
                        stocks.Add(stock);
                    }
                }
            }
            int validas = esVenta ? ventas.Count : esConteo ? conteos.Count : stocks.Count;
            if (resultado.Errores.Count > 0)
            {
                resultado.FilasRechazadas = resultado.Errores.Where(e => e.Fila > 0).Select(e => e.Fila).Distinct().Count();
                if (!pParcial || validas == 0)
                {
                    resultado.FilasSinUbicar = 0;
                    return;
                }
            }
            if (validas == 0)
            {
                resultado.Errores.Add(new ErrorImportacion(0, "importar.errVacio"));
                return;
            }

            ImportacionBE importacion = pImportacion;
            importacion.Fecha = DateTime.Now;
            importacion.CantidadFilas = validas;
            importacion.Estado = ImportacionBE.ESTADO_APLICADA;
            if (importacion.MetodoIntegracion != null)
            {
                importacion.Rechazados = resultado.FilasRechazadas;
                importacion.ErroresIntegracion = resultado.Errores.Count == 0 ? null : string.Join("\n", resultado.Errores.Take(ERRORES_GUARDADOS)
                    .Select(e => string.Join("\t", new[] { e.Fila.ToString(), e.Clave }.Concat(e.Parametros.Select(p => Convert.ToString(p, CultureInfo.InvariantCulture))))));
            }
            var codigos = new List<int>();
            string tabla;
            if (esVenta)
            {
                resultado.CodigoImportacion = importacionDAL.RegistrarVentas(importacion, ventas, codigos);
                tabla = "Venta";
            }
            else if (esConteo)
            {
                resultado.CodigoImportacion = importacionDAL.RegistrarConteos(importacion, conteos, codigos);
                tabla = "ConteoCirculacion";
            }
            else
            {
                resultado.CodigoImportacion = importacionDAL.RegistrarStock(importacion, stocks, codigos);
                tabla = "Stock";
            }
            resultado.FilasImportadas = validas;
            digitos.ActualizarDigitoFila("Importacion", resultado.CodigoImportacion);
            if (importacion.MetodoIntegracion != null) digitos.ActualizarDigitoFila("IntegracionLote", resultado.CodigoImportacion);
            digitos.ActualizarDigitoFilas(tabla, codigos.Cast<object>());
            if (esConteo) new CirculacionBLL().Recalcular(codigoLocal);
        }

        // Borra todas las ventas que entraron con una importación (por ejemplo, si el archivo se importó dos veces)
        public int DeshacerImportacion(int pCodigoImportacion)
        {
            ControlAcceso.Validar(EntidadEmpresa.Importacion, pCodigoImportacion);
            ImportacionBE importacion = importacionDAL.ObtenerImportacionPorCodigo(pCodigoImportacion);
            if (importacion == null || !importacion.PuedeDeshacer) throw new ExcepcionTraducible("importar.errNoDeshacer");
            int borradas = importacionDAL.DeshacerImportacion(pCodigoImportacion);
            bool esConteo = importacion.Tipo == ImportacionBE.TIPO_CONTEO;
            digitos.ActualizarDigitoVertical(esConteo ? "ConteoCirculacion" : "Venta");
            digitos.ActualizarDigitoFila("Importacion", pCodigoImportacion);
            if (esConteo) new CirculacionBLL().Recalcular(importacion.CodigoLocal);
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}",
                $"Deshacer importación de {(esConteo ? "conteos" : "ventas")} ({borradas} registros, {importacion.NombreArchivo})", "Gestión operaciones", 2);
            return borradas;
        }

        #region Lectura y validación
        private static List<string[]> LeerArchivo(string pNombreArchivo, Stream pArchivo, string pTipo, ResultadoImportacion pResultado)
        {
            if (pArchivo == null || string.IsNullOrEmpty(pNombreArchivo))
            {
                pResultado.Errores.Add(new ErrorImportacion(0, "importar.errSinArchivo"));
                return null;
            }
            ILectorDatos lector = ElegirLector(pNombreArchivo);
            if (lector == null)
            {
                pResultado.Errores.Add(new ErrorImportacion(0, "importar.errFormato"));
                return null;
            }
            if (pArchivo.CanSeek && pArchivo.Length > MAXIMO_BYTES)
            {
                pResultado.Errores.Add(new ErrorImportacion(0, "importar.errTamanio", MAXIMO_BYTES / (1024 * 1024)));
                return null;
            }
            List<string[]> filas;
            try
            {
                byte[] contenido;
                using (var memoria = new MemoryStream())
                {
                    pArchivo.CopyTo(memoria);
                    contenido = memoria.ToArray();
                }
                // Strategy: cada lector sabe leer su formato; acá solo se usa el resultado
                filas = lector.Leer(contenido, pTipo).Where(f => f.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
            }
            catch (ExcepcionTraducible error)
            {
                pResultado.Errores.Add(new ErrorImportacion(0, error.Clave, error.Parametros));
                return null;
            }
            catch (Exception)
            {
                pResultado.Errores.Add(new ErrorImportacion(0, "importar.errArchivoIlegible"));
                return null;
            }
            if (filas.Count < 2)
            {
                pResultado.Errores.Add(new ErrorImportacion(0, "importar.errVacio"));
                return null;
            }
            if (filas.Count - 1 > MAXIMO_FILAS)
            {
                pResultado.Errores.Add(new ErrorImportacion(0, "importar.errMaximoFilas", MAXIMO_FILAS));
                return null;
            }
            return filas;
        }

        private static Dictionary<string, int> MapearColumnas(string[] pEncabezado)
        {
            var columnas = new Dictionary<string, int>();
            for (int i = 0; i < pEncabezado.Length; i++)
            {
                string nombre = Normalizar(pEncabezado[i]);
                foreach (var alias in ALIAS_COLUMNAS)
                {
                    if (!columnas.ContainsKey(alias.Key) && alias.Value.Contains(nombre)) columnas[alias.Key] = i;
                }
            }
            return columnas;
        }

        // Minúsculas, sin tildes, sin espacios ni guiones: "Código producto" -> "codigoproducto"
        private static string Normalizar(string pTexto)
        {
            string descompuesto = (pTexto ?? "").Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in descompuesto)
            {
                if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            }
            return sb.ToString();
        }

        private static string Celda(string[] pFila, Dictionary<string, int> pColumnas, string pColumna)
        {
            int indice;
            if (!pColumnas.TryGetValue(pColumna, out indice) || indice >= pFila.Length) return "";
            return (pFila[indice] ?? "").Trim();
        }

        private static ProductoImportable LeerProducto(string pCodigo, Dictionary<int, ProductoImportable> pProductos, int pFila, ResultadoImportacion pResultado)
        {
            int? numeroSerie = LeerNumeroSerie(pCodigo);
            ProductoImportable producto;
            if (numeroSerie == null)
            {
                pResultado.Errores.Add(new ErrorImportacion(pFila, "importar.errCodigo", pCodigo));
                return null;
            }
            if (!pProductos.TryGetValue(numeroSerie.Value, out producto))
            {
                pResultado.Errores.Add(new ErrorImportacion(pFila, "importar.errProductoNoExiste", pCodigo));
                return null;
            }
            if (!producto.Activo)
            {
                pResultado.Errores.Add(new ErrorImportacion(pFila, "importar.errProductoInactivo", pCodigo));
                return null;
            }
            return producto;
        }

        // Acepta "PROD-001", "prod-1", "001" o "1"
        public static int? LeerNumeroSerie(string pCodigo)
        {
            string codigo = (pCodigo ?? "").Trim().ToUpperInvariant();
            if (codigo.StartsWith("PROD-")) codigo = codigo.Substring(5);
            decimal numero;
            if (!decimal.TryParse(codigo, NumberStyles.Number, CultureInfo.InvariantCulture, out numero)) return null;
            if (numero <= 0 || numero != decimal.Truncate(numero) || numero > int.MaxValue) return null;
            return (int)numero;
        }

        private static VentaBE LeerVenta(string[] pFila, Dictionary<string, int> pColumnas, ProductoImportable pProducto, int pCodigoLocal, int pNumeroFila, ResultadoImportacion pResultado)
        {
            int erroresAntes = pResultado.Errores.Count;
            string textoFecha = Celda(pFila, pColumnas, COL_FECHA);
            DateTime? fecha = LeerFecha(textoFecha);
            if (fecha == null) pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, "importar.errFecha", textoFecha));
            int? cantidad = LeerEntero(Celda(pFila, pColumnas, COL_CANTIDAD), COL_CANTIDAD, pNumeroFila, pResultado);
            string textoImporte = Celda(pFila, pColumnas, COL_IMPORTE);
            decimal? importe = null;
            if (textoImporte != "")
            {
                importe = LeerNumero(textoImporte);
                if (importe == null) pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, "importar.errNumero", COL_IMPORTE, textoImporte));
            }
            if (pProducto == null || pResultado.Errores.Count > erroresAntes) return null;

            decimal importeFinal;
            string error = VentaBLL.ValidarVenta(fecha.Value, cantidad.Value, importe, pProducto.Precio, out importeFinal);
            if (error != null)
            {
                pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, error));
                return null;
            }
            return VentaBLL.ArmarVenta(pCodigoLocal, pProducto.CodigoProducto, fecha.Value, cantidad.Value, importeFinal);
        }

        private static StockBE LeerStock(string[] pFila, Dictionary<string, int> pColumnas, ProductoImportable pProducto, int pCodigoLocal, int pNumeroFila, ResultadoImportacion pResultado)
        {
            int erroresAntes = pResultado.Errores.Count;
            int? cantidad = LeerEntero(Celda(pFila, pColumnas, COL_CANTIDAD), COL_CANTIDAD, pNumeroFila, pResultado);
            string textoMinimo = Celda(pFila, pColumnas, COL_MINIMO);
            string textoMaximo = Celda(pFila, pColumnas, COL_MAXIMO);
            int? minimo = textoMinimo == "" ? null : LeerEntero(textoMinimo, COL_MINIMO, pNumeroFila, pResultado);
            int? maximo = textoMaximo == "" ? null : LeerEntero(textoMaximo, COL_MAXIMO, pNumeroFila, pResultado);
            if (pProducto == null || pResultado.Errores.Count > erroresAntes) return null;

            string error = StockBLL.ValidarStock(cantidad.Value, minimo, maximo);
            if (error != null)
            {
                pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, error));
                return null;
            }
            return new StockBE(0, pCodigoLocal, pProducto.CodigoProducto, cantidad.Value, minimo, maximo, DateTime.Now.ToString("yyyy-MM"), DateTime.Now);
        }

        // Conteo de personas: sector vacío = sensor de la entrada; la fecha y hora no puede ser futura
        private static ConteoBE LeerConteo(string[] pFila, Dictionary<string, int> pColumnas, HashSet<int> pSectoresDelLocal, int pCodigoLocal, int pNumeroFila, ResultadoImportacion pResultado)
        {
            int erroresAntes = pResultado.Errores.Count;
            string textoSector = Celda(pFila, pColumnas, COL_SECTOR);
            int? sector = null;
            if (textoSector != "")
            {
                int codigo;
                if (!int.TryParse(textoSector, NumberStyles.None, CultureInfo.InvariantCulture, out codigo) || !pSectoresDelLocal.Contains(codigo))
                    pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, "integracion.errSectorNoExiste", textoSector));
                else sector = codigo;
            }
            string textoFecha = Celda(pFila, pColumnas, COL_FECHAHORA);
            DateTime fechaHora;
            if (!DateTime.TryParse(textoFecha, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out fechaHora))
                pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, "integracion.errFechaHora", textoFecha));
            else if (fechaHora > DateTime.Now.AddMinutes(10))
                pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, "integracion.errFechaFutura", textoFecha));
            int? personas = LeerEntero(Celda(pFila, pColumnas, COL_PERSONAS), COL_PERSONAS, pNumeroFila, pResultado);
            if (personas != null && personas.Value < 0) pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, "importar.errNumero", COL_PERSONAS, personas.Value));
            if (pResultado.Errores.Count > erroresAntes) return null;
            return new ConteoBE { CodigoLocal = pCodigoLocal, CodigoSector = sector, FechaHora = fechaHora, Personas = personas.Value };
        }

        private static int? LeerEntero(string pTexto, string pColumna, int pNumeroFila, ResultadoImportacion pResultado)
        {
            decimal? numero = LeerNumero(pTexto);
            if (numero == null || numero != decimal.Truncate(numero.Value) || Math.Abs(numero.Value) > int.MaxValue)
            {
                pResultado.Errores.Add(new ErrorImportacion(pNumeroFila, "importar.errNumero", pColumna, pTexto));
                return null;
            }
            return (int)numero.Value;
        }

        // Acepta "8400.5" (Excel / invariante), "8400,5" y "8.400,50" (formato argentino), "8,400.50" y "$ 8400"
        public static decimal? LeerNumero(string pTexto)
        {
            string texto = (pTexto ?? "").Replace("$", "").Replace(" ", "").Replace(" ", "").Trim();
            if (texto == "") return null;
            int ultimoPunto = texto.LastIndexOf('.');
            int ultimaComa = texto.LastIndexOf(',');
            if (ultimoPunto >= 0 && ultimaComa >= 0)
            {
                // El separador que aparece último es el decimal; el otro es de miles
                texto = ultimaComa > ultimoPunto ? texto.Replace(".", "").Replace(',', '.') : texto.Replace(",", "");
            }
            else if (ultimaComa >= 0)
            {
                texto = texto.Replace(',', '.');
            }
            else if (texto.Count(c => c == '.') > 1)
            {
                texto = texto.Replace(".", ""); // "1.234.567": solo puede ser separador de miles
            }
            decimal valor;
            if (decimal.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out valor)) return valor;
            return null;
        }

        // Fecha como texto (2026-10-15, 15/10/2026...) o como número de serie de Excel (días desde 1899-12-30)
        public static DateTime? LeerFecha(string pTexto)
        {
            string texto = (pTexto ?? "").Trim();
            if (texto == "") return null;
            DateTime fecha;
            if (DateTime.TryParseExact(texto, FORMATOS_FECHA, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha)) return fecha.Date;
            double serie;
            if (texto.IndexOfAny(new[] { '-', '/' }) < 0
                && double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out serie) && serie >= 1 && serie < 2958466)
            {
                return DateTime.FromOADate(serie).Date;
            }
            return null;
        }
        #endregion
    }
}
