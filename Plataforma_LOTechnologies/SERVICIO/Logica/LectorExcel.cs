using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace SERVICIO.Logica
{
    /// <summary>
    /// Patrón Strategy — rol: ESTRATEGIA CONCRETA. Lee la primera hoja de un libro de Excel (.xlsx).
    /// Un .xlsx es un ZIP con archivos XML adentro, así que se lee sin librerías externas.
    /// </summary>
    public class LectorExcel : ILectorDatos
    {
        private static readonly XNamespace NS_HOJA = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace NS_RELACION = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace NS_PAQUETE = "http://schemas.openxmlformats.org/package/2006/relationships";

        #region Strategy — Estrategia concreta: implementación de ILectorDatos
        public string Extension
        {
            get { return ".xlsx"; }
        }
        public List<string[]> Leer(byte[] pContenido, string pTipo)
        {
            return LeerExcel(new MemoryStream(pContenido));
        }
        #endregion

        #region Excel
        private static List<string[]> LeerExcel(Stream pArchivo)
        {
            using (var zip = new ZipArchive(pArchivo, ZipArchiveMode.Read))
            {
                List<string> textosCompartidos = LeerTextosCompartidos(zip);
                XDocument hoja = AbrirXml(zip, ObtenerRutaPrimeraHoja(zip));
                if (hoja == null) throw new ExcepcionTraducible("importar.errArchivoIlegible");

                var filas = new List<string[]>();
                foreach (XElement fila in hoja.Descendants(NS_HOJA + "row"))
                {
                    var celdas = new SortedDictionary<int, string>();
                    int columnaSiguiente = 0;
                    foreach (XElement celda in fila.Elements(NS_HOJA + "c"))
                    {
                        // La referencia (A1, C7...) dice la columna: Excel omite las celdas vacías
                        string referencia = (string)celda.Attribute("r");
                        int columna = referencia == null ? columnaSiguiente : IndiceColumna(referencia);
                        celdas[columna] = ValorCelda(celda, textosCompartidos);
                        columnaSiguiente = columna + 1;
                    }
                    if (celdas.Count == 0) continue;
                    var valores = new string[celdas.Keys.Max() + 1];
                    for (int i = 0; i < valores.Length; i++) valores[i] = celdas.ContainsKey(i) ? celdas[i] : "";
                    filas.Add(valores);
                }
                return filas;
            }
        }
        // Los textos de las celdas se guardan una sola vez en sharedStrings.xml y la celda guarda el índice
        private static List<string> LeerTextosCompartidos(ZipArchive pZip)
        {
            var textos = new List<string>();
            XDocument documento = AbrirXml(pZip, "xl/sharedStrings.xml");
            if (documento == null) return textos;
            foreach (XElement item in documento.Root.Elements(NS_HOJA + "si"))
            {
                // Un texto con formato mixto viene partido en varios <r><t>: se concatenan
                textos.Add(string.Concat(item.Descendants(NS_HOJA + "t").Select(t => t.Value)));
            }
            return textos;
        }
        // La primera hoja según el orden de workbook.xml (no necesariamente sheet1.xml)
        private static string ObtenerRutaPrimeraHoja(ZipArchive pZip)
        {
            XDocument libro = AbrirXml(pZip, "xl/workbook.xml");
            XDocument relaciones = AbrirXml(pZip, "xl/_rels/workbook.xml.rels");
            XElement primera = libro?.Descendants(NS_HOJA + "sheet").FirstOrDefault();
            if (primera != null && relaciones != null)
            {
                string id = (string)primera.Attribute(NS_RELACION + "id");
                XElement relacion = relaciones.Root.Elements(NS_PAQUETE + "Relationship").FirstOrDefault(r => (string)r.Attribute("Id") == id);
                string destino = (string)relacion?.Attribute("Target");
                if (!string.IsNullOrEmpty(destino))
                {
                    return destino.StartsWith("/") ? destino.TrimStart('/') : "xl/" + destino;
                }
            }
            return "xl/worksheets/sheet1.xml";
        }
        private static string ValorCelda(XElement pCelda, List<string> pTextosCompartidos)
        {
            string tipo = (string)pCelda.Attribute("t");
            if (tipo == "inlineStr")
            {
                return string.Concat(pCelda.Descendants(NS_HOJA + "t").Select(t => t.Value)).Trim();
            }
            string valor = (string)pCelda.Element(NS_HOJA + "v") ?? "";
            if (tipo == "s")
            {
                int indice;
                return int.TryParse(valor, out indice) && indice >= 0 && indice < pTextosCompartidos.Count ? pTextosCompartidos[indice].Trim() : "";
            }
            return valor.Trim();
        }
        private static int IndiceColumna(string pReferencia)
        {
            int indice = 0;
            foreach (char c in pReferencia)
            {
                if (!char.IsLetter(c)) break;
                indice = indice * 26 + (char.ToUpperInvariant(c) - 'A' + 1);
            }
            return indice - 1;
        }
        private static XDocument AbrirXml(ZipArchive pZip, string pRuta)
        {
            ZipArchiveEntry entrada = pZip.Entries.FirstOrDefault(e => string.Equals(e.FullName, pRuta, StringComparison.OrdinalIgnoreCase));
            if (entrada == null) return null;
            using (Stream flujo = entrada.Open())
            {
                return XDocument.Load(flujo);
            }
        }
        #endregion
    }
}
