using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;

namespace DAL
{
    // Una fila de una tabla con sus campos sensibles (para la migración al cifrado)
    public class FilaCifrado
    {
        public object ClavePrimaria { get; set; }
        public Dictionary<string, string> Valores { get; set; } = new Dictionary<string, string>();
    }

    // Lectura y escritura genérica de los campos cifrados (CifradoCampos.CAMPOS). La usa la migración de datos existentes.
    public class CifradoDAL
    {
        private AccesoDatos acceso = new AccesoDatos();
        public const int LARGO_CIFRADO = 4000;

        // El texto cifrado (AES + Base64) ocupa más que el original: una columna NVARCHAR(50) no alcanza.
        // Si la columna es más chica que NVARCHAR(4000) (y no es MAX), la amplía conservando si acepta NULL.
        // Agrandar una columna NVARCHAR está permitido aunque tenga índices o estadísticas.
        // Devuelve true si la modificó.
        public bool AmpliarColumna(string pTabla, string pColumna)
        {
            string consulta = @"SELECT DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, IS_NULLABLE FROM INFORMATION_SCHEMA.COLUMNS
                                WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @Tabla AND COLUMN_NAME = @Columna";
            string tipo;
            int largo;
            bool aceptaNull;
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(consulta, CO))
            {
                CM.Parameters.AddWithValue("@Tabla", pTabla);
                CM.Parameters.AddWithValue("@Columna", pColumna);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    if (!DR.Read()) throw new InvalidOperationException($"No existe la columna {pTabla}.{pColumna} en la base.");
                    tipo = DR["DATA_TYPE"].ToString().ToLowerInvariant();
                    largo = DR["CHARACTER_MAXIMUM_LENGTH"] == DBNull.Value ? 0 : Convert.ToInt32(DR["CHARACTER_MAXIMUM_LENGTH"]);
                    aceptaNull = DR["IS_NULLABLE"].ToString() == "YES";
                }
            }
            if (tipo == "nvarchar" && (largo == -1 || largo >= LARGO_CIFRADO)) return false;

            string alter = $"ALTER TABLE [dbo].[{pTabla}] ALTER COLUMN [{pColumna}] NVARCHAR({LARGO_CIFRADO}) {(aceptaNull ? "NULL" : "NOT NULL")}";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(alter, CO))
            {
                CO.Open();
                CM.ExecuteNonQuery();
            }
            return true;
        }

        public List<FilaCifrado> ObtenerFilas(string pTabla, string pClavePrimaria, string[] pColumnas)
        {
            var filas = new List<FilaCifrado>();
            string columnas = string.Join(", ", pColumnas.Select(c => $"[{c}]"));
            string query = $"SELECT [{pClavePrimaria}], {columnas} FROM [{pTabla}]";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read())
                    {
                        var fila = new FilaCifrado { ClavePrimaria = DR[pClavePrimaria] };
                        foreach (string columna in pColumnas)
                        {
                            fila.Valores[columna] = DR[columna] == DBNull.Value ? null : DR[columna].ToString();
                        }
                        filas.Add(fila);
                    }
                }
            }
            return filas;
        }

        // Guarda los valores de varias filas en una transacción: se actualiza todo o nada
        public void ActualizarFilas(string pTabla, string pClavePrimaria, List<FilaCifrado> pFilas)
        {
            using (SqlConnection CO = acceso.NuevaConexion())
            {
                CO.Open();
                using (SqlTransaction TR = CO.BeginTransaction())
                {
                    try
                    {
                        foreach (FilaCifrado fila in pFilas)
                        {
                            List<string> columnas = fila.Valores.Keys.ToList();
                            string asignaciones = string.Join(", ", columnas.Select((c, i) => $"[{c}] = @V{i}"));
                            string query = $"UPDATE [{pTabla}] SET {asignaciones} WHERE [{pClavePrimaria}] = @PK";
                            using (SqlCommand CM = new SqlCommand(query, CO, TR))
                            {
                                for (int i = 0; i < columnas.Count; i++)
                                {
                                    CM.Parameters.AddWithValue("@V" + i, (object)fila.Valores[columnas[i]] ?? DBNull.Value);
                                }
                                CM.Parameters.AddWithValue("@PK", fila.ClavePrimaria);
                                CM.ExecuteNonQuery();
                            }
                        }
                        TR.Commit();
                    }
                    catch
                    {
                        TR.Rollback();
                        throw;
                    }
                }
            }
        }
    }
}
