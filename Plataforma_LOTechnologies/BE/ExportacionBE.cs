using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BE
{
    // Una venta tal como se exporta a XML (mismo formato que se importa)
    public class VentaExportada
    {
        public string CodigoInterno { get; set; } // PROD-001
        public DateTime Fecha { get; set; }
        public int Cantidad { get; set; }
        public decimal ImporteTotal { get; set; }
    }
    // El stock de un producto en un local tal como se exporta a XML
    public class StockExportado
    {
        public string CodigoInterno { get; set; }
        public string NombreProducto { get; set; }
        public int Cantidad { get; set; }
        public int? Minimo { get; set; }
        public int? Maximo { get; set; }
    }
}
