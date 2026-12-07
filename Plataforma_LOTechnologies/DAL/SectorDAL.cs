using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;

namespace DAL
{
    public class SectorDAL
    {
        private AccesoDatos acceso = new AccesoDatos();
        public List<SectorListado> ObtenerSectoresPorLocal(int pCodigoLocal)
        {
            List<SectorListado> sectores = new List<SectorListado>();
            string query = @"SELECT s.CodigoSector, s.CodigoLocal, s.Nombre, s.Tipo, s.Ubicacion, s.Circulacion, s.Descripcion, s.Estado, s.Superficie,
                            (SELECT COUNT(*) FROM ProductoUbicacion pu WHERE pu.CodigoSector = s.CodigoSector) AS CantidadProductos FROM Sector s WHERE s.CodigoLocal = @CodigoLocal";
            // El nombre está cifrado: el orden alfabético se hace en C# después de descifrar
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoLocal", pCodigoLocal);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        sectores.Add(new SectorListado
                        {
                            CodigoSector = int.Parse(DR["CodigoSector"].ToString()),
                            CodigoLocal = int.Parse(DR["CodigoLocal"].ToString()),
                            Nombre = CifradoCampos.DescifrarTexto(DR["Nombre"]),
                            Tipo = DR["Tipo"] == DBNull.Value ? "" : DR["Tipo"].ToString(),
                            Ubicacion = DR["Ubicacion"] == DBNull.Value ? "" : DR["Ubicacion"].ToString(),
                            Circulacion = DR["Circulacion"] == DBNull.Value ? (decimal?)null : decimal.Parse(DR["Circulacion"].ToString()),
                            Descripcion = CifradoCampos.DescifrarTexto(DR["Descripcion"]),
                            Estado = bool.Parse(DR["Estado"].ToString()),
                            CantidadProductos = int.Parse(DR["CantidadProductos"].ToString()),
                            Superficie = DR["Superficie"] == DBNull.Value ? (decimal?)null : decimal.Parse(DR["Superficie"].ToString())
                        });
                    }
                }
            }
            return sectores.OrderBy(s => s.Nombre, CifradoCampos.COMPARADOR).ToList();
        }
        public SectorBE ObtenerSectorPorCodigo(int pCodigoSector)
        {
            SectorBE sector = null;
            string query = @"SELECT CodigoSector, CodigoLocal, Nombre, Tipo, Ubicacion, Circulacion, Descripcion, Estado, Superficie FROM Sector WHERE CodigoSector = @CodigoSector";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoSector", pCodigoSector);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    if (DR.Read())
                    {
                        sector = new SectorBE(int.Parse(DR["CodigoSector"].ToString()), int.Parse(DR["CodigoLocal"].ToString()), CifradoCampos.DescifrarTexto(DR["Nombre"]),
                                          DR["Tipo"] == DBNull.Value ? "" : DR["Tipo"].ToString(), DR["Ubicacion"] == DBNull.Value ? "" : DR["Ubicacion"].ToString(),
                                          DR["Circulacion"] == DBNull.Value ? (decimal?)null : decimal.Parse(DR["Circulacion"].ToString()),
                                          CifradoCampos.DescifrarTexto(DR["Descripcion"]), bool.Parse(DR["Estado"].ToString()),
                                          DR["Superficie"] == DBNull.Value ? (decimal?)null : decimal.Parse(DR["Superficie"].ToString()));
                    }
                }
            }
            return sector;
        }
        public int AgregarSector(SectorBE pSector)
        {
            string query = @"INSERT INTO Sector (CodigoLocal, Nombre, Tipo, Ubicacion, Circulacion, Descripcion, Estado, Superficie)
                             VALUES (@CodigoLocal, @Nombre, @Tipo, @Ubicacion, @Circulacion, @Descripcion, @Estado, @Superficie);
                             SELECT CAST(SCOPE_IDENTITY() AS INT);";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoLocal", pSector.CodigoLocal);
                CM.Parameters.AddWithValue("@Nombre", CifradoCampos.Cifrar(pSector.Nombre));
                CM.Parameters.AddWithValue("@Tipo", (object)pSector.Tipo ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Ubicacion", (object)pSector.Ubicacion ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Circulacion", (object)pSector.Circulacion ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Descripcion", (object)CifradoCampos.Cifrar(pSector.Descripcion) ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Superficie", (object)pSector.Superficie ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Estado", pSector.Estado);
                CO.Open();
                return (int)CM.ExecuteScalar();
            }
        }
        // Superficie y ubicación calculadas a partir del plano dibujado del local
        // Circulación calculada con los conteos de personas de la integración
        public void ActualizarCirculacion(int pCodigoSector, decimal? pCirculacion)
        {
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand("UPDATE Sector SET Circulacion = @Circulacion WHERE CodigoSector = @CodigoSector", CO))
            {
                CM.Parameters.AddWithValue("@Circulacion", (object)pCirculacion ?? DBNull.Value);
                CM.Parameters.AddWithValue("@CodigoSector", pCodigoSector);
                CO.Open();
                CM.ExecuteNonQuery();
            }
        }
        public void ActualizarDatosDelPlano(int pCodigoSector, decimal pSuperficie, string pUbicacion)
        {
            string query = "UPDATE Sector SET Superficie = @Superficie, Ubicacion = @Ubicacion WHERE CodigoSector = @CodigoSector";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@Superficie", pSuperficie);
                CM.Parameters.AddWithValue("@Ubicacion", pUbicacion);
                CM.Parameters.AddWithValue("@CodigoSector", pCodigoSector);
                CO.Open();
                CM.ExecuteNonQuery();
            }
        }
        public void ModificarSector(SectorBE pSector)
        {
            string query = @"UPDATE Sector SET Nombre = @Nombre, Tipo = @Tipo, Ubicacion = @Ubicacion, Circulacion = @Circulacion, Descripcion = @Descripcion, Superficie = @Superficie WHERE CodigoSector = @CodigoSector";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoSector", pSector.CodigoSector);
                CM.Parameters.AddWithValue("@Nombre", CifradoCampos.Cifrar(pSector.Nombre));
                CM.Parameters.AddWithValue("@Tipo", (object)pSector.Tipo ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Ubicacion", (object)pSector.Ubicacion ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Circulacion", (object)pSector.Circulacion ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Descripcion", (object)CifradoCampos.Cifrar(pSector.Descripcion) ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Superficie", (object)pSector.Superficie ?? DBNull.Value);
                CO.Open();
                CM.ExecuteNonQuery();
            }
        }
    }
}
