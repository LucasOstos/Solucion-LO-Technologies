using System;
using System.Collections.Generic;
using System.Linq;
using DAL;

namespace SERVICIO.Logica
{
    public class ResultadoMigracionCifrado
    {
        public int ColumnasAmpliadas { get; set; }
        public int RegistrosCifrados { get; set; }
        public Dictionary<string, int> PorTabla { get; } = new Dictionary<string, int>();
    }

    /// <summary>
    /// Cifra con AES los datos sensibles que todavía están en texto normal (los cargados antes del cifrado o los que
    /// vuelven al restaurar un backup viejo). Se ejecuta al iniciar la aplicación (Global.asax) y después de cada restore.
    /// Es segura de repetir: un valor ya cifrado se detecta y no se vuelve a cifrar.
    /// Antes de cifrar, amplía las columnas que son muy chicas para el texto cifrado (NVARCHAR(4000)).
    /// Después de cifrar, recalcula los dígitos verificadores de las filas que cambió.
    /// </summary>
    public class MigracionCifrado
    {
        private readonly CifradoDAL cifradoDAL = new CifradoDAL();
        private readonly DigitoVerificador digitos = new DigitoVerificador();

        public ResultadoMigracionCifrado CifrarDatosPendientes()
        {
            var resultado = new ResultadoMigracionCifrado();
            foreach (var tabla in CifradoCampos.CAMPOS)
            {
                string nombreTabla = tabla.Key;
                string clavePrimaria = tabla.Value.Item1;
                string[] columnas = tabla.Value.Item2;

                foreach (string columna in columnas)
                {
                    if (cifradoDAL.AmpliarColumna(nombreTabla, columna)) resultado.ColumnasAmpliadas++;
                }

                var pendientes = new List<FilaCifrado>();
                foreach (FilaCifrado fila in cifradoDAL.ObtenerFilas(nombreTabla, clavePrimaria, columnas))
                {
                    var cambios = new FilaCifrado { ClavePrimaria = fila.ClavePrimaria };
                    foreach (string columna in columnas)
                    {
                        string valor = fila.Valores[columna];
                        if (string.IsNullOrEmpty(valor) || CifradoCampos.EstaCifrado(valor)) continue;
                        string texto = columna == "UsuarioEmail" ? CifradoCampos.NormalizarEmail(valor) : valor;
                        cambios.Valores[columna] = CifradoCampos.Cifrar(texto);
                    }
                    if (cambios.Valores.Count > 0) pendientes.Add(cambios);
                }
                if (pendientes.Count == 0) continue;

                cifradoDAL.ActualizarFilas(nombreTabla, clavePrimaria, pendientes);
                digitos.ActualizarDigitoFilas(nombreTabla, pendientes.Select(f => f.ClavePrimaria));
                resultado.PorTabla[nombreTabla] = pendientes.Count;
                resultado.RegistrosCifrados += pendientes.Count;
            }
            if (resultado.RegistrosCifrados > 0 || resultado.ColumnasAmpliadas > 0)
            {
                string detalle = string.Join(", ", resultado.PorTabla.Select(t => $"{t.Key}: {t.Value}"));
                string descripcion = $"Cifrado AES de datos existentes: {resultado.RegistrosCifrados} registros ({detalle}), {resultado.ColumnasAmpliadas} columnas ampliadas";
                SucesoServicio.Instancia.RegistrarSuceso("Sistema", Recortar(descripcion), "Seguridad", 2);
            }
            return resultado;
        }
        // La descripción de la bitácora tiene largo limitado
        private static string Recortar(string pTexto)
        {
            return pTexto.Length <= 230 ? pTexto : pTexto.Substring(0, 230);
        }
    }
}
