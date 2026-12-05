using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;

namespace DAL
{
    public class EmpresaDAL
    {
        private AccesoDatos acceso = new AccesoDatos();

        public List<EmpresaBE> ObtenerEmpresas()
        {
            List<EmpresaBE> empresas = new List<EmpresaBE>();
            string query = "SELECT CodigoEmpresa, RazonSocial, CUIT, Correo, Telefono, Direccion, Estado FROM Empresa WHERE Estado = 1";

            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        EmpresaBE empresa = new EmpresaBE(int.Parse(DR["CodigoEmpresa"].ToString()), CifradoCampos.DescifrarTexto(DR["RazonSocial"]),
                                            CifradoCampos.DescifrarTexto(DR["CUIT"]), CifradoCampos.DescifrarTexto(DR["Correo"]), LeerTelefono(DR), CifradoCampos.DescifrarTexto(DR["Direccion"]), bool.Parse(DR["Estado"].ToString()));
                        empresas.Add(empresa);
                    }
                }
            }
            return empresas;
        }
        public List<EmpresaBE> ObtenerEmpresasListado(string pBusqueda, bool? pEstado)
        {
            List<EmpresaBE> empresas = new List<EmpresaBE>();
            string query = @"SELECT e.CodigoEmpresa, e.RazonSocial, e.CUIT, e.Correo, e.Telefono, e.Direccion, e.Estado,
                      (SELECT COUNT(*) FROM Local l WHERE l.CodigoEmpresa = e.CodigoEmpresa) AS CantidadLocales,
                      (SELECT COUNT(*) FROM Usuario u WHERE u.UsuarioCodigoEmpresa = e.CodigoEmpresa AND u.UsuarioEstadoActivo = 1) AS CantidadUsuarios
                      FROM Empresa e
                      WHERE (@Estado IS NULL OR e.Estado = @Estado)";
            // Razón social y CUIT están cifrados: la búsqueda y el orden se hacen en C# después de descifrar
            string busqueda = (pBusqueda ?? "").Trim();
            string busquedaCuit = busqueda.Replace("-", "");

            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@Estado", (object)pEstado ?? DBNull.Value);

                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        EmpresaBE empresa = new EmpresaBE(
                            int.Parse(DR["CodigoEmpresa"].ToString()),
                            CifradoCampos.DescifrarTexto(DR["RazonSocial"]),
                            CifradoCampos.DescifrarTexto(DR["CUIT"]),
                            CifradoCampos.DescifrarTexto(DR["Correo"]),
                            LeerTelefono(DR),
                            CifradoCampos.DescifrarTexto(DR["Direccion"]),
                            bool.Parse(DR["Estado"].ToString()));
                        empresa.CantidadLocales = int.Parse(DR["CantidadLocales"].ToString());
                        empresa.CantidadUsuarios = int.Parse(DR["CantidadUsuarios"].ToString());
                        empresas.Add(empresa);
                    }
                }
            }
            return empresas
                .Where(e => busqueda == "" || CifradoCampos.Contiene(e.RazonSocial, busqueda)
                            || (busquedaCuit != "" && (e.CUIT ?? "").Replace("-", "").Contains(busquedaCuit)))
                .OrderBy(e => e.RazonSocial, CifradoCampos.COMPARADOR)
                .ToList();
        }
        private static string LeerTelefono(SqlDataReader DR)
        {
            return CifradoCampos.DescifrarTexto(DR["Telefono"]);
        }
        // El CUIT está cifrado y puede estar guardado con o sin guiones: se compara en C# después de descifrar
        public bool ExisteCUIT(string pCUIT, int pExcluirCodigoEmpresa = 0)
        {
            string buscado = (pCUIT ?? "").Replace("-", "");
            string query = "SELECT CUIT FROM Empresa WHERE CodigoEmpresa <> @Excluir";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@Excluir", pExcluirCodigoEmpresa);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        if (CifradoCampos.DescifrarTexto(DR["CUIT"]).Replace("-", "") == buscado) return true;
                    }
                }
            }
            return false;
        }
        public int AgregarEmpresa(EmpresaBE pEmpresa)
        {
            string query = @"INSERT INTO Empresa (RazonSocial, CUIT, Correo, Telefono, Direccion, Estado)
                             VALUES (@RazonSocial, @CUIT, @Correo, @Telefono, @Direccion, @Estado); SELECT CAST(SCOPE_IDENTITY() AS INT);";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@RazonSocial", CifradoCampos.Cifrar(pEmpresa.RazonSocial));
                CM.Parameters.AddWithValue("@CUIT", CifradoCampos.Cifrar(pEmpresa.CUIT));
                CM.Parameters.AddWithValue("@Correo", CifradoCampos.Cifrar(pEmpresa.Correo));
                CM.Parameters.AddWithValue("@Telefono", string.IsNullOrEmpty(pEmpresa.Telefono) ? (object)DBNull.Value : CifradoCampos.Cifrar(pEmpresa.Telefono));
                CM.Parameters.AddWithValue("@Direccion", CifradoCampos.Cifrar(pEmpresa.Direccion));
                CM.Parameters.AddWithValue("@Estado", pEmpresa.Estado);
                CO.Open();
                return (int)CM.ExecuteScalar();
            }
        }
        public void ModificarEmpresa(EmpresaBE pEmpresa)
        {
            string query = @"UPDATE Empresa SET RazonSocial = @RazonSocial, CUIT = @CUIT, Correo = @Correo, Telefono = @Telefono, Direccion = @Direccion WHERE CodigoEmpresa = @CodigoEmpresa";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoEmpresa", pEmpresa.CodigoEmpresa);
                CM.Parameters.AddWithValue("@RazonSocial", CifradoCampos.Cifrar(pEmpresa.RazonSocial));
                CM.Parameters.AddWithValue("@CUIT", CifradoCampos.Cifrar(pEmpresa.CUIT));
                CM.Parameters.AddWithValue("@Correo", CifradoCampos.Cifrar(pEmpresa.Correo));
                CM.Parameters.AddWithValue("@Telefono", string.IsNullOrEmpty(pEmpresa.Telefono) ? (object)DBNull.Value : CifradoCampos.Cifrar(pEmpresa.Telefono));
                CM.Parameters.AddWithValue("@Direccion", CifradoCampos.Cifrar(pEmpresa.Direccion));
                CO.Open();
                CM.ExecuteNonQuery();
            }
        }
        public int ContarUsuariosActivos(int pCodigoEmpresa)
        {
            string query = "SELECT COUNT(*) FROM Usuario WHERE UsuarioCodigoEmpresa = @CodigoEmpresa AND UsuarioEstadoActivo = 1";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCodigoEmpresa);
                CO.Open();
                return (int)CM.ExecuteScalar();
            }
        }
        public void CambiarEstado(int pCodigoEmpresa, bool pNuevoEstado)
        {
            string query = "UPDATE Empresa SET Estado = @Estado WHERE CodigoEmpresa = @CodigoEmpresa";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@Estado", pNuevoEstado);
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCodigoEmpresa);
                CO.Open();
                CM.ExecuteNonQuery();
            }
        }
        public EmpresaBE ObtenerEmpresaPorCodigo(int pCodigoEmpresa)
        {
            EmpresaBE empresa = null;
            string query = "SELECT CodigoEmpresa, RazonSocial, CUIT, Correo, Telefono, Direccion, Estado FROM Empresa WHERE CodigoEmpresa = @CodigoEmpresa";

            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoEmpresa", pCodigoEmpresa);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    if (DR.Read())
                    {
                        empresa = new EmpresaBE(
                            int.Parse(DR["CodigoEmpresa"].ToString()),
                            CifradoCampos.DescifrarTexto(DR["RazonSocial"]),
                            CifradoCampos.DescifrarTexto(DR["CUIT"]),
                            CifradoCampos.DescifrarTexto(DR["Correo"]),
                            LeerTelefono(DR),
                            CifradoCampos.DescifrarTexto(DR["Direccion"]),
                            bool.Parse(DR["Estado"].ToString()));
                    }
                }
            }
            return empresa;
        }
    }
}
