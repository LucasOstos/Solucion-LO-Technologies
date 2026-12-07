using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BE
{
    public class ImportacionBE
    {
        public const string TIPO_VENTA = "Venta";
        public const string TIPO_STOCK = "Stock";
        public const string TIPO_CONTEO = "Conteo"; // conteos de personas: solo llegan por la integración
        public const string ESTADO_APLICADA = "Aplicada";
        public const string ESTADO_DESHECHA = "Deshecha";
        // Usuario con el que quedan registrados los lotes que llegan por el web service
        public const string USUARIO_INTEGRACION = "Integración POS";
        public const string ORIGEN_INTEGRACION = "Integración";
        public int CodigoImportacion { get; set; }
        public int CodigoLocal { get; set; }
        public string Tipo { get; set; }
        public string NombreArchivo { get; set; }
        public DateTime Fecha { get; set; }
        public string Usuario { get; set; }
        public int CantidadFilas { get; set; }
        public string Estado { get; set; }
        // Solo para los lotes de la integración (tabla IntegracionLote); null en los archivos
        public string MetodoIntegracion { get; set; }
        public int Rechazados { get; set; }
        public string ErroresIntegracion { get; set; } // un error por línea: fila<TAB>clave<TAB>parámetros...
        //Se pueden deshacer las ventas y los conteos (el stock importado reemplaza al anterior)
        public bool PuedeDeshacer
        {
            get { return (Tipo == TIPO_VENTA || Tipo == TIPO_CONTEO) && Estado == ESTADO_APLICADA; }
        }
        // De dónde vino el lote: Integración, CSV, Excel o XML
        public string Origen
        {
            get
            {
                if (MetodoIntegracion != null) return ORIGEN_INTEGRACION;
                string nombre = (NombreArchivo ?? "").ToLowerInvariant();
                if (nombre.EndsWith(".csv")) return "CSV";
                if (nombre.EndsWith(".xlsx") || nombre.EndsWith(".xls")) return "Excel";
                if (nombre.EndsWith(".xml")) return "XML";
                return "";
            }
        }
    }
    public class ErrorImportacion
    {
        public int Fila { get; set; }
        public string Clave { get; set; }
        public object[] Parametros { get; set; } = new object[0];
        public ErrorImportacion(int pFila, string pClave, params object[] pParametros)
        {
            Fila = pFila;
            Clave = pClave;
            Parametros = pParametros ?? new object[0];
        }
    }
    public class ResultadoImportacion
    {
        public bool Exito { get { return Errores.Count == 0 && FilasImportadas > 0; } }
        public int CodigoImportacion { get; set; }
        public int FilasImportadas { get; set; }
        public int FilasSinUbicar { get; set; }
        public int FilasRechazadas { get; set; } // integración: filas con error que no se guardaron (las demás sí)
        public List<ErrorImportacion> Errores { get; set; } = new List<ErrorImportacion>();
    }
    public class ProductoImportable
    {
        public int CodigoProducto { get; set; }
        public int NumeroSerie { get; set; }
        public bool Activo { get; set; }
        public decimal? Precio { get; set; }
        public bool UbicadoEnLocal { get; set; }
    }
}
