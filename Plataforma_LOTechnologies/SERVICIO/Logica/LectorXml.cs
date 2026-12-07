using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using BE;

namespace SERVICIO.Logica
{
    /// <summary>
    /// Patrón Strategy — rol: ESTRATEGIA CONCRETA. Lee archivos XML de ventas, de stock o de conteos de personas (estos solo por la integración).
    /// Antes de leer, valida el archivo contra su esquema XSD (Esquemas/Ventas.xsd o Esquemas/Stock.xsd, en la carpeta del sitio).
    /// Devuelve las mismas filas que los lectores tabulares, así la validación de cada registro es la misma para todos los formatos.
    /// </summary>
    public class LectorXml : ILectorDatos
    {
        public const string CARPETA_ESQUEMAS = "Esquemas";
        // Estructura de cada tipo: elemento raíz, elemento de cada registro, archivo del esquema y atributos (= columnas)
        private static readonly Dictionary<string, FormatoXml> FORMATOS = new Dictionary<string, FormatoXml>
        {
            { ImportacionBE.TIPO_VENTA, new FormatoXml("Ventas", "Venta", "Ventas.xsd", "codigo", "fecha", "cantidad", "importe") },
            { ImportacionBE.TIPO_STOCK, new FormatoXml("Stock", "Producto", "Stock.xsd", "codigo", "cantidad", "minimo", "maximo") },
            { ImportacionBE.TIPO_CONTEO, new FormatoXml("Conteos", "Conteo", "Conteos.xsd", "sector", "fechaHora", "personas") }
        };

        #region Strategy — Estrategia concreta: implementación de ILectorDatos
        public string Extension
        {
            get { return ".xml"; }
        }
        public List<string[]> Leer(byte[] pContenido, string pTipo)
        {
            FormatoXml formato;
            if (pTipo == null || !FORMATOS.TryGetValue(pTipo, out formato)) throw new ExcepcionTraducible("importar.errArchivoIlegible");

            XDocument documento = Cargar(pContenido);
            string raiz = documento.Root.Name.LocalName;
            if (raiz != formato.Raiz) throw new ExcepcionTraducible("importar.errXmlRaiz", formato.Raiz, raiz);
            Validar(documento, formato);

            var filas = new List<string[]> { formato.Columnas };
            foreach (XElement registro in documento.Root.Elements(formato.Registro))
            {
                filas.Add(formato.Columnas.Select(c => ((string)registro.Attribute(c) ?? "").Trim()).ToArray());
            }
            return filas;
        }
        #endregion

        // Atributo del elemento raíz (por ejemplo codigoLocal, que la integración necesita para saber de qué local son los datos).
        // Se llama después de Leer, que ya validó el documento.
        public static string AtributoRaiz(byte[] pContenido, string pAtributo)
        {
            XDocument documento = Cargar(pContenido);
            return ((string)documento.Root.Attribute(pAtributo) ?? "").Trim();
        }
        #region XML y esquema
        // Sin DTD ni referencias externas: un XML malicioso no puede leer archivos del servidor (XXE)
        private static XDocument Cargar(byte[] pContenido)
        {
            var opciones = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            try
            {
                using (var memoria = new MemoryStream(pContenido))
                using (XmlReader lector = XmlReader.Create(memoria, opciones))
                {
                    return XDocument.Load(lector, LoadOptions.SetLineInfo);
                }
            }
            catch (XmlException error)
            {
                throw new ExcepcionTraducible("importar.errXmlMalFormado", Math.Max(1, error.LineNumber));
            }
        }
        // Valida contra el XSD y corta en el primer error, indicando la línea del archivo
        private static void Validar(XDocument pDocumento, FormatoXml pFormato)
        {
            XmlSchemaSet esquemas = ObtenerEsquema(pFormato.Esquema);
            string mensaje = null;
            int linea = 0;
            pDocumento.Validate(esquemas, (origen, evento) =>
            {
                if (mensaje != null) return;
                mensaje = evento.Message;
                IXmlLineInfo info = origen as IXmlLineInfo;
                linea = info != null && info.HasLineInfo() ? info.LineNumber : evento.Exception?.LineNumber ?? 0;
            });
            if (mensaje != null) throw new ExcepcionTraducible("importar.errXmlEsquema", linea, mensaje);
        }
        private static XmlSchemaSet ObtenerEsquema(string pArchivo)
        {
            string ruta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, CARPETA_ESQUEMAS, pArchivo);
            if (!File.Exists(ruta)) throw new ExcepcionTraducible("importar.errSinEsquema", pArchivo);
            var esquemas = new XmlSchemaSet { XmlResolver = null };
            using (XmlReader lector = XmlReader.Create(ruta, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            {
                esquemas.Add(null, lector);
            }
            return esquemas;
        }
        private class FormatoXml
        {
            public string Raiz, Registro, Esquema;
            public string[] Columnas;
            public FormatoXml(string pRaiz, string pRegistro, string pEsquema, params string[] pColumnas)
            {
                Raiz = pRaiz;
                Registro = pRegistro;
                Esquema = pEsquema;
                Columnas = pColumnas;
            }
        }
        #endregion
    }
}
