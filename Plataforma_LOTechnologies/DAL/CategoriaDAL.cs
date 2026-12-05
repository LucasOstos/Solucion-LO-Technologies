using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;

namespace DAL
{
    public class CategoriaDAL
    {
        private AccesoDatos acceso = new AccesoDatos();
        public List<CategoriaBE> ObtenerCategorias(int pCodigoEmpresa)
        {
            List<CategoriaBE> categorias = new List<CategoriaBE>();
            // El nombre está cifrado: el orden alfabético se hace en C# después de descifrar
            string query = "SELECT CodigoCategoria, Nombre, Descripcion, Estado FROM Categoria WHERE Estado = 1 AND CodigoEmpresa = @CodigoEmpresa";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCodigoEmpresa);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        CategoriaBE categoria = new CategoriaBE(int.Parse(DR["CodigoCategoria"].ToString()), CifradoCampos.DescifrarTexto(DR["Nombre"]), CifradoCampos.DescifrarTexto(DR["Descripcion"]),
                                                                bool.Parse(DR["Estado"].ToString()));
                        categorias.Add(categoria);
                    }
                }
            }
            return categorias.OrderBy(c => c.Nombre, CifradoCampos.COMPARADOR).ToList();
        }
        public CategoriaBE ObtenerCategoriaPorCodigo(int pCodigoCategoria)
        {
            CategoriaBE categoria = null;
            string query = "SELECT CodigoCategoria, Nombre, Descripcion, Estado FROM Categoria WHERE CodigoCategoria = @CodigoCategoria";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoCategoria", pCodigoCategoria);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    if (DR.Read())
                    {
                        categoria = new CategoriaBE(int.Parse(DR["CodigoCategoria"].ToString()), CifradoCampos.DescifrarTexto(DR["Nombre"]), CifradoCampos.DescifrarTexto(DR["Descripcion"]), 
                                                    bool.Parse(DR["Estado"].ToString()));
                    }
                }
            }
            return categoria;
        }
        public int AgregarCategoria(CategoriaBE pCategoria)
        {
            string query = @"INSERT INTO Categoria (Nombre, Descripcion, Estado, CodigoEmpresa) VALUES (@Nombre, @Descripcion, @Estado, @CodigoEmpresa); SELECT CAST(SCOPE_IDENTITY() AS INT);";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@Nombre", CifradoCampos.Cifrar(pCategoria.Nombre));
                CM.Parameters.AddWithValue("@Descripcion", (object)CifradoCampos.Cifrar(pCategoria.Descripcion) ?? DBNull.Value);
                CM.Parameters.AddWithValue("@Estado", pCategoria.Estado);
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCategoria.CodigoEmpresa);
                CO.Open();
                return (int)CM.ExecuteScalar();
            }
        }
        public void ModificarCategoria(CategoriaBE pCategoria)
        {
            string query = "UPDATE Categoria SET Nombre = @Nombre, Descripcion = @Descripcion WHERE CodigoCategoria = @CodigoCategoria";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoCategoria", pCategoria.CodigoCategoria);
                CM.Parameters.AddWithValue("@Nombre", CifradoCampos.Cifrar(pCategoria.Nombre));
                CM.Parameters.AddWithValue("@Descripcion", (object)CifradoCampos.Cifrar(pCategoria.Descripcion) ?? DBNull.Value);
                CO.Open();
                CM.ExecuteNonQuery();
            }
        }
    }
}
