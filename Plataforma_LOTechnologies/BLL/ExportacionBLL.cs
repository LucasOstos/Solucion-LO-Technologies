using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    // Exporta ventas, stock y productos a XML. Ventas y stock usan el mismo formato que se importa
    // (Esquemas/Ventas.xsd y Esquemas/Stock.xsd), así un archivo exportado se puede volver a importar.
    public class ExportacionBLL
    {
        private ExportacionDAL exportacionDAL = new ExportacionDAL();
        private LocalDAL localDAL = new LocalDAL();
        private ProductoBLL productoBLL = new ProductoBLL();

        public byte[] ExportarVentas(int pCodigoLocal, string pPeriodoDesde)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            List<VentaExportada> ventas = exportacionDAL.ObtenerVentas(pCodigoLocal, pPeriodoDesde);
            XElement raiz = Raiz("Ventas", pCodigoLocal);
            foreach (VentaExportada venta in ventas)
            {
                raiz.Add(new XElement("Venta",
                    new XAttribute("codigo", venta.CodigoInterno),
                    new XAttribute("fecha", venta.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    new XAttribute("cantidad", venta.Cantidad),
                    new XAttribute("importe", Numero(venta.ImporteTotal))));
            }
            RegistrarSuceso("ventas", ventas.Count);
            return Guardar(raiz);
        }

        public byte[] ExportarStock(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            List<StockExportado> stock = exportacionDAL.ObtenerStock(pCodigoLocal);
            XElement raiz = Raiz("Stock", pCodigoLocal);
            foreach (StockExportado item in stock)
            {
                var elemento = new XElement("Producto",
                    new XAttribute("codigo", item.CodigoInterno),
                    new XAttribute("nombre", item.NombreProducto),
                    new XAttribute("cantidad", item.Cantidad));
                if (item.Minimo != null) elemento.Add(new XAttribute("minimo", item.Minimo.Value));
                if (item.Maximo != null) elemento.Add(new XAttribute("maximo", item.Maximo.Value));
                raiz.Add(elemento);
            }
            RegistrarSuceso("stock", stock.Count);
            return Guardar(raiz);
        }

        // Catálogo de la empresa con el sector de cada producto en el local elegido
        public byte[] ExportarProductos(int pCodigoLocal)
        {
            List<ProductoListado> productos = productoBLL.ObtenerProductosListado(pCodigoLocal, "", null);
            XElement raiz = Raiz("Productos", pCodigoLocal);
            foreach (ProductoListado producto in productos.OrderBy(p => p.CodigoInterno))
            {
                var elemento = new XElement("Producto",
                    new XAttribute("codigo", producto.CodigoInterno),
                    new XAttribute("nombre", producto.Nombre),
                    new XAttribute("categoria", producto.NombreCategoria));
                if (producto.NombreSector != null) elemento.Add(new XAttribute("sector", producto.NombreSector));
                if (producto.Precio != null) elemento.Add(new XAttribute("precio", Numero(producto.Precio.Value)));
                elemento.Add(new XAttribute("stock", producto.Stock));
                elemento.Add(new XAttribute("activo", producto.Estado == 1 ? "true" : "false"));
                raiz.Add(elemento);
            }
            RegistrarSuceso("productos", productos.Count);
            return Guardar(raiz);
        }

        #region Armado del XML
        private XElement Raiz(string pNombre, int pCodigoLocal)
        {
            LocalBE local = localDAL.ObtenerLocalPorCodigo(pCodigoLocal);
            var raiz = new XElement(pNombre,
                new XAttribute("local", local == null ? "" : local.Nombre),
                new XAttribute("generado", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)));
            // Con el código del local, un archivo de ventas o de stock exportado también se puede enviar por la integración (IntegracionWS)
            if (pNombre == "Ventas" || pNombre == "Stock") raiz.Add(new XAttribute("codigoLocal", pCodigoLocal));
            return raiz;
        }
        private static string Numero(decimal pValor)
        {
            return pValor.ToString("0.##", CultureInfo.InvariantCulture);
        }
        private static byte[] Guardar(XElement pRaiz)
        {
            var opciones = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
            using (var memoria = new MemoryStream())
            {
                using (XmlWriter escritor = XmlWriter.Create(memoria, opciones))
                {
                    new XDocument(new XDeclaration("1.0", "utf-8", null), pRaiz).Save(escritor);
                }
                return memoria.ToArray();
            }
        }
        private static void RegistrarSuceso(string pQue, int pCantidad)
        {
            Usuario usuario = Sesion.Instancia.Usuario;
            SucesoServicio.Instancia.RegistrarSuceso($"{usuario.Nombre} {usuario.Apellido}",
                $"Exportar {pQue} a XML ({pCantidad} registros)", "Gestión operaciones", 2);
        }
        #endregion
    }
}
