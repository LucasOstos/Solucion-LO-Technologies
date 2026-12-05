using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SERVICIO.Logica
{
    /// <summary>
    /// Patrón Strategy — rol: ESTRATEGIA CONCRETA. Lee archivos CSV (texto separado por ";" o ",").
    /// </summary>
    public class LectorCsv : ILectorDatos
    {
        #region Strategy — Estrategia concreta: implementación de ILectorDatos
        public string Extension
        {
            get { return ".csv"; }
        }
        public List<string[]> Leer(byte[] pContenido, string pTipo)
        {
            return LeerCsv(pContenido);
        }
        #endregion

        #region CSV
        // Separador ";" o ",": se toma el que aparezca más en la primera línea (encabezado).
        // Respeta comillas dobles (un campo "1.234,50" o con el separador adentro).
        private static List<string[]> LeerCsv(byte[] pContenido)
        {
            string texto;
            try
            {
                // UTF-8 estricto: si el archivo no es UTF-8 válido lanza una excepción
                texto = new UTF8Encoding(false, true).GetString(pContenido);
            }
            catch (DecoderFallbackException)
            {
                // Un CSV guardado desde Excel en Windows suele venir en ANSI (Windows-1252)
                texto = Encoding.GetEncoding(1252).GetString(pContenido);
            }
            texto = texto.TrimStart('﻿');
            string primeraLinea = texto.Split('\n')[0];
            char separador = primeraLinea.Count(c => c == ';') >= primeraLinea.Count(c => c == ',') ? ';' : ',';

            var filas = new List<string[]>();
            var campos = new List<string>();
            var campo = new StringBuilder();
            bool entreComillas = false;
            for (int i = 0; i < texto.Length; i++)
            {
                char c = texto[i];
                if (entreComillas)
                {
                    if (c == '"' && i + 1 < texto.Length && texto[i + 1] == '"') { campo.Append('"'); i++; }
                    else if (c == '"') entreComillas = false;
                    else campo.Append(c);
                }
                else if (c == '"') entreComillas = true;
                else if (c == separador) { campos.Add(campo.ToString().Trim()); campo.Clear(); }
                else if (c == '\n')
                {
                    campos.Add(campo.ToString().Trim()); campo.Clear();
                    filas.Add(campos.ToArray()); campos.Clear();
                }
                else if (c != '\r') campo.Append(c);
            }
            if (campo.Length > 0 || campos.Count > 0)
            {
                campos.Add(campo.ToString().Trim());
                filas.Add(campos.ToArray());
            }
            return filas;
        }
        #endregion
    }
}
