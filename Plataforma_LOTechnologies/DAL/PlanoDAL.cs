using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using BE;

namespace DAL
{
    // Plano dibujado de un layout: tamaño de la grilla (tabla LayoutGrilla) y celdas ocupadas (tabla LayoutCelda)
    public class PlanoDAL
    {
        private AccesoDatos acceso = new AccesoDatos();

        // null = el layout no tiene plano dibujado (por ejemplo, un layout viejo cargado como imagen)
        public PlanoLocal ObtenerPlano(int pCodigoLayout)
        {
            PlanoLocal plano = LeerPlano("LayoutGrilla", "LayoutCelda", "CodigoLayout", pCodigoLayout);
            if (plano != null) plano.CodigoLayout = pCodigoLayout;
            return plano;
        }
        // Plano propuesto de un escenario (null = escenario creado sin plano, con la lista de acciones)
        public PlanoLocal ObtenerPlanoEscenario(int pCodigoEscenario)
        {
            return LeerPlano("EscenarioGrilla", "EscenarioCelda", "CodigoEscenario", pCodigoEscenario);
        }
        private PlanoLocal LeerPlano(string pTablaGrilla, string pTablaCelda, string pColumnaClave, int pCodigo)
        {
            PlanoLocal plano;
            using (SqlConnection CO = acceso.NuevaConexion())
            {
                CO.Open();
                using (SqlCommand CM = new SqlCommand($"SELECT Columnas, Filas, MetrosPorCelda FROM {pTablaGrilla} WHERE {pColumnaClave} = @Codigo", CO))
                {
                    CM.Parameters.AddWithValue("@Codigo", pCodigo);
                    using (SqlDataReader DR = CM.ExecuteReader())
                    {
                        if (!DR.Read()) return null;
                        plano = new PlanoLocal
                        {
                            Columnas = Convert.ToInt32(DR["Columnas"]),
                            Filas = Convert.ToInt32(DR["Filas"]),
                            MetrosPorCelda = Convert.ToDecimal(DR["MetrosPorCelda"])
                        };
                    }
                }
                using (SqlCommand CM = new SqlCommand($"SELECT Fila, Columna, Tipo, CodigoSector FROM {pTablaCelda} WHERE {pColumnaClave} = @Codigo ORDER BY Fila, Columna", CO))
                {
                    CM.Parameters.AddWithValue("@Codigo", pCodigo);
                    using (SqlDataReader DR = CM.ExecuteReader())
                    {
                        while (DR.Read())
                        {
                            plano.Celdas.Add(new CeldaPlano
                            {
                                Fila = Convert.ToInt32(DR["Fila"]),
                                Columna = Convert.ToInt32(DR["Columna"]),
                                Tipo = DR["Tipo"].ToString(),
                                CodigoSector = DR["CodigoSector"] == DBNull.Value ? (int?)null : Convert.ToInt32(DR["CodigoSector"])
                            });
                        }
                    }
                }
            }
            return plano;
        }
        // Inserta el plano de un escenario dentro de una transacción abierta (la del alta del escenario). Devuelve los códigos de las celdas.
        internal static List<int> InsertarPlanoEscenario(int pCodigoEscenario, PlanoLocal pPlano, SqlConnection CO, SqlTransaction TR)
        {
            using (SqlCommand CM = new SqlCommand("INSERT INTO EscenarioGrilla (CodigoEscenario, Columnas, Filas, MetrosPorCelda) VALUES (@Codigo, @Columnas, @Filas, @MetrosPorCelda)", CO, TR))
            {
                CM.Parameters.AddWithValue("@Codigo", pCodigoEscenario);
                CM.Parameters.AddWithValue("@Columnas", pPlano.Columnas);
                CM.Parameters.AddWithValue("@Filas", pPlano.Filas);
                CM.Parameters.AddWithValue("@MetrosPorCelda", pPlano.MetrosPorCelda);
                CM.ExecuteNonQuery();
            }
            var codigos = new List<int>();
            string query = @"INSERT INTO EscenarioCelda (CodigoEscenario, Fila, Columna, Tipo, CodigoSector) OUTPUT INSERTED.CodigoCelda
                             VALUES (@Codigo, @Fila, @Columna, @Tipo, @CodigoSector)";
            foreach (CeldaPlano celda in pPlano.Celdas)
            {
                using (SqlCommand CM = new SqlCommand(query, CO, TR))
                {
                    CM.Parameters.AddWithValue("@Codigo", pCodigoEscenario);
                    CM.Parameters.AddWithValue("@Fila", celda.Fila);
                    CM.Parameters.AddWithValue("@Columna", celda.Columna);
                    CM.Parameters.AddWithValue("@Tipo", celda.Tipo);
                    CM.Parameters.AddWithValue("@CodigoSector", (object)celda.CodigoSector ?? DBNull.Value);
                    codigos.Add((int)CM.ExecuteScalar());
                }
            }
            return codigos;
        }

        // Layouts del local que tienen plano dibujado
        public HashSet<int> ObtenerLayoutsConPlano(int pCodigoLocal)
        {
            var codigos = new HashSet<int>();
            string query = "SELECT g.CodigoLayout FROM LayoutGrilla g INNER JOIN Layout l ON l.CodigoLayout = g.CodigoLayout WHERE l.CodigoLocal = @CodigoLocal";
            using (SqlConnection CO = acceso.NuevaConexion())
            using (SqlCommand CM = new SqlCommand(query, CO))
            {
                CM.Parameters.AddWithValue("@CodigoLocal", pCodigoLocal);
                CO.Open();
                using (SqlDataReader DR = CM.ExecuteReader())
                {
                    while (DR.Read()) codigos.Add(DR.GetInt32(0));
                }
            }
            return codigos;
        }

        // Reemplaza el plano completo en una transacción (tamaño + todas las celdas). Devuelve los códigos de las celdas nuevas.
        public List<int> GuardarPlano(PlanoLocal pPlano)
        {
            var codigosCeldas = new List<int>();
            using (SqlConnection CO = acceso.NuevaConexion())
            {
                CO.Open();
                using (SqlTransaction TR = CO.BeginTransaction())
                {
                    try
                    {
                        string queryGrilla = @"IF EXISTS (SELECT 1 FROM LayoutGrilla WHERE CodigoLayout = @CodigoLayout)
                                                   UPDATE LayoutGrilla SET Columnas = @Columnas, Filas = @Filas, MetrosPorCelda = @MetrosPorCelda WHERE CodigoLayout = @CodigoLayout
                                               ELSE
                                                   INSERT INTO LayoutGrilla (CodigoLayout, Columnas, Filas, MetrosPorCelda) VALUES (@CodigoLayout, @Columnas, @Filas, @MetrosPorCelda)";
                        using (SqlCommand CM = new SqlCommand(queryGrilla, CO, TR))
                        {
                            CM.Parameters.AddWithValue("@CodigoLayout", pPlano.CodigoLayout);
                            CM.Parameters.AddWithValue("@Columnas", pPlano.Columnas);
                            CM.Parameters.AddWithValue("@Filas", pPlano.Filas);
                            CM.Parameters.AddWithValue("@MetrosPorCelda", pPlano.MetrosPorCelda);
                            CM.ExecuteNonQuery();
                        }
                        using (SqlCommand CM = new SqlCommand("DELETE FROM LayoutCelda WHERE CodigoLayout = @CodigoLayout", CO, TR))
                        {
                            CM.Parameters.AddWithValue("@CodigoLayout", pPlano.CodigoLayout);
                            CM.ExecuteNonQuery();
                        }
                        string queryCelda = @"INSERT INTO LayoutCelda (CodigoLayout, Fila, Columna, Tipo, CodigoSector) OUTPUT INSERTED.CodigoCelda
                                              VALUES (@CodigoLayout, @Fila, @Columna, @Tipo, @CodigoSector)";
                        foreach (CeldaPlano celda in pPlano.Celdas)
                        {
                            using (SqlCommand CM = new SqlCommand(queryCelda, CO, TR))
                            {
                                CM.Parameters.AddWithValue("@CodigoLayout", pPlano.CodigoLayout);
                                CM.Parameters.AddWithValue("@Fila", celda.Fila);
                                CM.Parameters.AddWithValue("@Columna", celda.Columna);
                                CM.Parameters.AddWithValue("@Tipo", celda.Tipo);
                                CM.Parameters.AddWithValue("@CodigoSector", (object)celda.CodigoSector ?? DBNull.Value);
                                codigosCeldas.Add((int)CM.ExecuteScalar());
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
            return codigosCeldas;
        }

        // Borra el plano de un layout (antes de borrar el layout). Devuelve true si tenía plano.
        public bool EliminarPlano(int pCodigoLayout)
        {
            using (SqlConnection CO = acceso.NuevaConexion())
            {
                CO.Open();
                using (SqlTransaction TR = CO.BeginTransaction())
                {
                    try
                    {
                        using (SqlCommand CM = new SqlCommand("DELETE FROM LayoutCelda WHERE CodigoLayout = @CodigoLayout", CO, TR))
                        {
                            CM.Parameters.AddWithValue("@CodigoLayout", pCodigoLayout);
                            CM.ExecuteNonQuery();
                        }
                        int borradas;
                        using (SqlCommand CM = new SqlCommand("DELETE FROM LayoutGrilla WHERE CodigoLayout = @CodigoLayout", CO, TR))
                        {
                            CM.Parameters.AddWithValue("@CodigoLayout", pCodigoLayout);
                            borradas = CM.ExecuteNonQuery();
                        }
                        TR.Commit();
                        return borradas > 0;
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
