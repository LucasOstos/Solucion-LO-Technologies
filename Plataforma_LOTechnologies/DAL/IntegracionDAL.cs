using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using BE;

namespace DAL
{
    /// <summary>
    /// Datos de la integración con el sistema de punto de venta: la clave de cada empresa,
    /// los conteos de personas y lo que el simulador necesita saber del local.
    /// </summary>
    public class IntegracionDAL
    {
        private AccesoDatos acceso = new AccesoDatos();

        #region Clave de integración (solo el hash)
        // Empresa dueña de la clave (null = la clave no existe)
        public int? ObtenerEmpresaPorClave(string pClaveHash)
        {
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand("SELECT CodigoEmpresa FROM IntegracionEmpresa WHERE ClaveHash = @ClaveHash", CO))
            {
                CM.Parameters.AddWithValue("@ClaveHash", pClaveHash);
                CO.Open();
                object valor = CM.ExecuteScalar();
                return valor == null || valor == DBNull.Value ? (int?)null : Convert.ToInt32(valor);
            }
        }
        public DateTime? ObtenerFechaClave(int pCodigoEmpresa)
        {
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand("SELECT FechaGeneracion FROM IntegracionEmpresa WHERE CodigoEmpresa = @CodigoEmpresa", CO))
            {
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCodigoEmpresa);
                CO.Open();
                object valor = CM.ExecuteScalar();
                return valor == null || valor == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(valor);
            }
        }
        // Una clave por empresa: si ya había una, la nueva la reemplaza (la anterior deja de funcionar)
        public void GuardarClave(int pCodigoEmpresa, string pClaveHash, DateTime pFecha)
        {
            string query = @"IF EXISTS (SELECT 1 FROM IntegracionEmpresa WHERE CodigoEmpresa = @CodigoEmpresa)
                                 UPDATE IntegracionEmpresa SET ClaveHash = @ClaveHash, FechaGeneracion = @Fecha WHERE CodigoEmpresa = @CodigoEmpresa
                             ELSE
                                 INSERT INTO IntegracionEmpresa (CodigoEmpresa, ClaveHash, FechaGeneracion) VALUES (@CodigoEmpresa, @ClaveHash, @Fecha)";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCodigoEmpresa);
                CM.Parameters.AddWithValue("@ClaveHash", pClaveHash);
                CM.Parameters.AddWithValue("@Fecha", pFecha);
                CO.Open();
                CM.ExecuteNonQuery();
            }
        }
        #endregion

        #region Conteos de personas
        public bool TieneConteos(int pCodigoLocal)
        {
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM ConteoCirculacion WHERE CodigoLocal = @CodigoLocal) THEN 1 ELSE 0 END", CO))
            {
                CM.Parameters.AddWithValue("@CodigoLocal", pCodigoLocal);
                CO.Open();
                return Convert.ToInt32(CM.ExecuteScalar()) == 1;
            }
        }
        // Personas contadas por sensor (clave null = entrada) en los pDias días que terminan en el último conteo del local
        public Dictionary<int, long> ObtenerPersonasPorSector(int pCodigoLocal, int pDias, out long pPersonasEntrada)
        {
            pPersonasEntrada = 0;
            var porSector = new Dictionary<int, long>();
            string query = @"DECLARE @Ultimo DATETIME = (SELECT MAX(FechaHora) FROM ConteoCirculacion WHERE CodigoLocal = @CodigoLocal);
                             SELECT CodigoSector, SUM(CAST(Personas AS BIGINT)) AS Personas FROM ConteoCirculacion
                             WHERE CodigoLocal = @CodigoLocal AND FechaHora > DATEADD(DAY, -@Dias, @Ultimo)
                             GROUP BY CodigoSector";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoLocal", pCodigoLocal);
                CM.Parameters.AddWithValue("@Dias", pDias);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        long personas = Convert.ToInt64(DR["Personas"]);
                        if (DR["CodigoSector"] == DBNull.Value) pPersonasEntrada = personas;
                        else porSector[Convert.ToInt32(DR["CodigoSector"])] = personas;
                    }
                }
            }
            return porSector;
        }
        #endregion

        #region Datos para el simulador
        // Productos activos con precio de la empresa: sector donde está en el local, unidades vendidas en los últimos 90 días y stock actual
        public List<ProductoSimulacion> ObtenerProductosParaSimular(int pCodigoEmpresa, int pCodigoLocal)
        {
            var productos = new List<ProductoSimulacion>();
            string query = @"SELECT p.CodigoProducto, p.NumeroSerie, p.Precio,
                             (SELECT TOP 1 pu.CodigoSector FROM ProductoUbicacion pu WHERE pu.CodigoProducto = p.CodigoProducto AND pu.CodigoLocal = @CodigoLocal ORDER BY pu.CodigoSector) AS CodigoSector,
                             ISNULL((SELECT SUM(v.Cantidad) FROM Venta v WHERE v.CodigoProducto = p.CodigoProducto AND v.CodigoLocal = @CodigoLocal
                                     AND v.Fecha >= DATEADD(DAY, -90, CAST(GETDATE() AS DATE))), 0) AS Vendido,
                             s.CantidadDisponible, s.Minimo, s.Maximo
                             FROM Producto p
                             LEFT JOIN Stock s ON s.CodigoProducto = p.CodigoProducto AND s.CodigoLocal = @CodigoLocal
                             WHERE p.CodigoEmpresa = @CodigoEmpresa AND p.Estado = 1 AND p.Precio IS NOT NULL AND p.Precio > 0";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCodigoEmpresa);
                CM.Parameters.AddWithValue("@CodigoLocal", pCodigoLocal);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        productos.Add(new ProductoSimulacion
                        {
                            CodigoProducto = Convert.ToInt32(DR["CodigoProducto"]),
                            NumeroSerie = Convert.ToInt32(DR["NumeroSerie"]),
                            Precio = Convert.ToDecimal(DR["Precio"]),
                            CodigoSector = DR["CodigoSector"] == DBNull.Value ? (int?)null : Convert.ToInt32(DR["CodigoSector"]),
                            VendidoHistorico = Convert.ToInt32(DR["Vendido"]),
                            StockActual = DR["CantidadDisponible"] == DBNull.Value ? (int?)null : Convert.ToInt32(DR["CantidadDisponible"]),
                            Minimo = DR["Minimo"] == DBNull.Value ? (int?)null : Convert.ToInt32(DR["Minimo"]),
                            Maximo = DR["Maximo"] == DBNull.Value ? (int?)null : Convert.ToInt32(DR["Maximo"])
                        });
                    }
                }
            }
            return productos;
        }
        #endregion
    }
}
