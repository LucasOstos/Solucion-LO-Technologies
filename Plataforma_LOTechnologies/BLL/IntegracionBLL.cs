using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    /// <summary>
    /// Integración con el sistema de punto de venta del cliente.
    /// - La empresa genera una clave de integración (se guarda solo su hash SHA-256, como las contraseñas).
    /// - El sistema del cliente llama al web service IntegracionWS con la clave y un XML de ventas, stock o conteos de personas.
    /// - Acá se valida la clave (identifica la empresa), el XML contra su XSD y el local, y se guardan las filas correctas
    ///   con la misma validación de la importación de archivos (ImportacionBLL.Procesar).
    /// Recibir* no usa la sesión: el web service se llama sin usuario conectado.
    /// </summary>
    public class IntegracionBLL
    {
        public const string METODO_VENTAS = "RecibirVentas";
        public const string METODO_STOCK = "RecibirStock";
        public const string METODO_CONTEOS = "RecibirConteos";
        public const int MAXIMO_FILAS = 20000;
        private const int ERRORES_EN_RESPUESTA = 100;
        private const string PREFIJO_CLAVE = "LOT-";

        private IntegracionDAL integracionDAL = new IntegracionDAL();
        private DigitoVerificador digitos = new DigitoVerificador();

        #region Clave de integración (pantalla Integración, con sesión)
        public EstadoClaveIntegracion ObtenerEstadoClave(int pCodigoLocal)
        {
            int codigoEmpresa = ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            DateTime? fecha = integracionDAL.ObtenerFechaClave(codigoEmpresa);
            return new EstadoClaveIntegracion { Generada = fecha != null, FechaGeneracion = fecha };
        }
        // Genera una clave nueva para la empresa del local y la devuelve: es la única vez que se puede ver.
        // Si ya había una, deja de funcionar.
        public string GenerarClave(int pCodigoLocal)
        {
            int codigoEmpresa = ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            if (codigoEmpresa <= 0) throw new ExcepcionTraducible("comun.datosInvalidos");
            bool habia = integracionDAL.ObtenerFechaClave(codigoEmpresa) != null;
            byte[] azar = new byte[20];
            using (var generador = RandomNumberGenerator.Create()) generador.GetBytes(azar);
            string clave = PREFIJO_CLAVE + string.Concat(azar.Select(b => b.ToString("x2")));
            integracionDAL.GuardarClave(codigoEmpresa, HashClave(clave), DateTime.Now);
            digitos.ActualizarDigitoFila("IntegracionEmpresa", codigoEmpresa);
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}",
                habia ? "Regenerar clave de integración" : "Generar clave de integración", "Seguridad", 2);
            return clave;
        }
        private static string HashClave(string pClave)
        {
            return Encriptado.Instancia.EncriptarContraseña((pClave ?? "").Trim());
        }
        #endregion

        #region Recepción (web service, sin sesión)
        public RespuestaIntegracion RecibirVentas(string pClave, string pXml)
        {
            return Recibir(pClave, pXml, ImportacionBE.TIPO_VENTA, METODO_VENTAS);
        }
        public RespuestaIntegracion RecibirStock(string pClave, string pXml)
        {
            return Recibir(pClave, pXml, ImportacionBE.TIPO_STOCK, METODO_STOCK);
        }
        public RespuestaIntegracion RecibirConteos(string pClave, string pXml)
        {
            return Recibir(pClave, pXml, ImportacionBE.TIPO_CONTEO, METODO_CONTEOS);
        }

        private RespuestaIntegracion Recibir(string pClave, string pXml, string pTipo, string pMetodo)
        {
            // 1. La clave identifica a la empresa
            int? codigoEmpresa = string.IsNullOrWhiteSpace(pClave) ? null : integracionDAL.ObtenerEmpresaPorClave(HashClave(pClave));
            if (codigoEmpresa == null)
            {
                SucesoServicio.Instancia.RegistrarSuceso(ImportacionBE.USUARIO_INTEGRACION, $"Envío rechazado ({pMetodo}): clave de integración inválida", "Seguridad", 3);
                return Rechazo("integracion.errClave");
            }
            // 2. El XML: tamaño, formato y esquema (LectorXml valida contra el XSD y no procesa DTD ni referencias externas)
            if (string.IsNullOrWhiteSpace(pXml)) return Rechazo("importar.errVacio");
            byte[] contenido = Encoding.UTF8.GetBytes(pXml);
            if (contenido.Length > ImportacionBLL.MAXIMO_BYTES) return Rechazo("importar.errTamanio", ImportacionBLL.MAXIMO_BYTES / (1024 * 1024));
            List<string[]> filas;
            string textoLocal;
            try
            {
                filas = new LectorXml().Leer(contenido, pTipo).Where(f => f.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
                textoLocal = LectorXml.AtributoRaiz(contenido, "codigoLocal");
            }
            catch (ExcepcionTraducible error)
            {
                return Rechazo(error.Clave, error.Parametros);
            }
            catch (Exception)
            {
                return Rechazo("importar.errArchivoIlegible");
            }
            // 3. El local tiene que ser de la empresa de la clave
            int codigoLocal;
            if (!int.TryParse(textoLocal, NumberStyles.None, CultureInfo.InvariantCulture, out codigoLocal)) return Rechazo("integracion.errSinLocal");
            int? empresaDelLocal = new AlcanceDAL().ObtenerEmpresa(EntidadEmpresa.Local, codigoLocal);
            if (empresaDelLocal != codigoEmpresa)
            {
                SucesoServicio.Instancia.RegistrarSuceso(ImportacionBE.USUARIO_INTEGRACION, $"Envío rechazado ({pMetodo}): el local {codigoLocal} no es de la empresa de la clave", "Seguridad", 3);
                return Rechazo("integracion.errLocalAjeno", codigoLocal);
            }
            if (filas.Count < 2) return Rechazo("importar.errVacio");
            if (filas.Count - 1 > MAXIMO_FILAS) return Rechazo("importar.errMaximoFilas", MAXIMO_FILAS);

            // 4. Cada fila con la misma validación que un archivo; se guardan las correctas
            var importacion = new ImportacionBE
            {
                CodigoLocal = codigoLocal,
                Tipo = pTipo,
                NombreArchivo = "IntegracionWS." + pMetodo,
                Usuario = ImportacionBE.USUARIO_INTEGRACION,
                MetodoIntegracion = pMetodo
            };
            var resultado = new ResultadoImportacion();
            new ImportacionBLL().Procesar(codigoEmpresa.Value, importacion, filas, true, resultado);

            var respuesta = new RespuestaIntegracion
            {
                Lote = resultado.CodigoImportacion,
                Aceptados = resultado.CodigoImportacion > 0 ? resultado.FilasImportadas : 0,
                Rechazados = resultado.CodigoImportacion > 0 ? resultado.FilasRechazadas : filas.Count - 1,
                Errores = resultado.Errores.Take(ERRORES_EN_RESPUESTA).Select(ConvertirError).ToList()
            };
            respuesta.Estado = respuesta.Lote == 0 ? RespuestaIntegracion.ESTADO_RECHAZADO
                             : respuesta.Rechazados > 0 ? RespuestaIntegracion.ESTADO_PARCIAL : RespuestaIntegracion.ESTADO_ACEPTADO;
            SucesoServicio.Instancia.RegistrarSuceso(ImportacionBE.USUARIO_INTEGRACION,
                respuesta.Lote == 0 ? $"Envío rechazado ({pMetodo}, local {codigoLocal}): ninguna fila válida"
                                    : $"Lote {respuesta.Lote} recibido ({pMetodo}, local {codigoLocal}): {respuesta.Aceptados} aceptados, {respuesta.Rechazados} rechazados",
                "Gestión operaciones", respuesta.Estado == RespuestaIntegracion.ESTADO_ACEPTADO ? 1 : 2);
            return respuesta;
        }
        private static RespuestaIntegracion Rechazo(string pClave, params object[] pParametros)
        {
            var respuesta = new RespuestaIntegracion { Estado = RespuestaIntegracion.ESTADO_RECHAZADO };
            respuesta.Errores.Add(ConvertirError(new ErrorImportacion(0, pClave, pParametros)));
            return respuesta;
        }
        private static ErrorIntegracion ConvertirError(ErrorImportacion pError)
        {
            return new ErrorIntegracion
            {
                Fila = pError.Fila,
                Clave = pError.Clave,
                Parametros = (pError.Parametros ?? new object[0]).Select(p => Convert.ToString(p, CultureInfo.InvariantCulture)).ToList()
            };
        }
        #endregion

        // Errores guardados de un lote (IntegracionLote.Errores): un error por línea, fila<TAB>clave<TAB>parámetros
        public static List<ErrorIntegracion> LeerErroresGuardados(string pTexto)
        {
            var errores = new List<ErrorIntegracion>();
            foreach (string linea in (pTexto ?? "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] partes = linea.TrimEnd('\r').Split('\t');
                int fila;
                if (partes.Length < 2 || !int.TryParse(partes[0], out fila)) continue;
                errores.Add(new ErrorIntegracion { Fila = fila, Clave = partes[1], Parametros = partes.Skip(2).ToList() });
            }
            return errores;
        }
    }
}
