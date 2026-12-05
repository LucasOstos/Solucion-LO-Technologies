using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;

namespace DAL
{
    public class ExportacionDAL
    {
        private AccesoDatos acceso = new AccesoDatos();

        // Ventas del local desde el período indicado (yyyy-MM), una por registro, de la más vieja a la más nueva
        public List<VentaExportada> ObtenerVentas(int pCodigoLocal, string pPeriodoDesde)
        {
            var ventas = new List<VentaExportada>();
            string query = @"SELECT p.NumeroSerie, v.Fecha, v.Cantidad, v.ImporteTotal FROM Venta v
                             INNER JOIN Producto p ON p.CodigoProducto = v.CodigoProducto
                             WHERE v.CodigoLocal = @CodigoLocal AND v.Periodo >= @PeriodoDesde ORDER BY v.Fecha, v.CodigoVenta";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoLocal", pCodigoLocal);
                CM.Parameters.AddWithValue("@PeriodoDesde", pPeriodoDesde);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        ventas.Add(new VentaExportada
                        {
                            CodigoInterno = $"PROD-{int.Parse(DR["NumeroSerie"].ToString()):D3}",
                            Fecha = Convert.ToDateTime(DR["Fecha"]),
                            Cantidad = int.Parse(DR["Cantidad"].ToString()),
                            ImporteTotal = decimal.Parse(DR["ImporteTotal"].ToString())
                        });
                    }
                }
            }
            return ventas;
        }

        // Stock actual de cada producto en el local
        public List<StockExportado> ObtenerStock(int pCodigoLocal)
        {
            var stock = new List<StockExportado>();
            string query = @"SELECT p.NumeroSerie, p.Nombre, st.CantidadDisponible, st.Minimo, st.Maximo FROM Stock st
                             INNER JOIN Producto p ON p.CodigoProducto = st.CodigoProducto
                             WHERE st.CodigoLocal = @CodigoLocal ORDER BY p.NumeroSerie";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoLocal", pCodigoLocal);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        stock.Add(new StockExportado
                        {
                            CodigoInterno = $"PROD-{int.Parse(DR["NumeroSerie"].ToString()):D3}",
                            NombreProducto = CifradoCampos.DescifrarTexto(DR["Nombre"]),
                            Cantidad = int.Parse(DR["CantidadDisponible"].ToString()),
                            Minimo = DR["Minimo"] == DBNull.Value ? (int?)null : int.Parse(DR["Minimo"].ToString()),
                            Maximo = DR["Maximo"] == DBNull.Value ? (int?)null : int.Parse(DR["Maximo"].ToString())
                        });
                    }
                }
            }
            return stock;
        }
    }
}
