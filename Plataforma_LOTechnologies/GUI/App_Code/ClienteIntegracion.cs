using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using BE;

/// <summary>
/// Cliente del web service IntegracionWS, como el que tendría el sistema de punto de venta del cliente.
/// Arma el mensaje SOAP 1.1, lo manda por HTTP POST (HTTPS cuando el sitio lo usa) y lee la respuesta.
/// Lo usa el sistema de punto de venta simulado de la pantalla Integración: el envío es real, pasa por la red
/// y por el web service igual que si viniera de otro sistema.
/// </summary>
public class ClienteIntegracion
{
    private const int TIEMPO_ESPERA_MS = 120000;
    private static readonly XNamespace SOAP = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace SERVICIO = IntegracionWS.ESPACIO_NOMBRES;

    private readonly string direccion;

    public ClienteIntegracion(string pDireccion)
    {
        direccion = pDireccion;
    }

    // Lo que mandó y lo que respondió el web service, para mostrarlo en la pantalla
    public class ResultadoEnvio
    {
        public RespuestaIntegracion Respuesta { get; set; }
        public string SoapEnviado { get; set; }
        public string SoapRecibido { get; set; }
        public int CodigoHttp { get; set; }
        public long Milisegundos { get; set; }
    }

    public ResultadoEnvio Enviar(string pMetodo, string pClave, string pXml)
    {
        var sobre = new XDocument(new XDeclaration("1.0", "utf-8", null),
            new XElement(SOAP + "Envelope", new XAttribute(XNamespace.Xmlns + "soap", SOAP),
                new XElement(SOAP + "Body",
                    new XElement(SERVICIO + pMetodo,
                        new XElement(SERVICIO + "claveIntegracion", pClave ?? ""),
                        new XElement(SERVICIO + "xml", pXml ?? "")))));
        string soap = sobre.Declaration + Environment.NewLine + sobre.Root.ToString(SaveOptions.DisableFormatting);
        var resultado = new ResultadoEnvio { SoapEnviado = soap };

        var pedido = (HttpWebRequest)WebRequest.Create(direccion);
        pedido.Method = "POST";
        pedido.ContentType = "text/xml; charset=utf-8";
        pedido.Headers.Add("SOAPAction", "\"" + IntegracionWS.ESPACIO_NOMBRES + "/" + pMetodo + "\"");
        pedido.Timeout = TIEMPO_ESPERA_MS;
        pedido.ServerCertificateValidationCallback = ValidarCertificado;
        byte[] cuerpo = Encoding.UTF8.GetBytes(soap);
        pedido.ContentLength = cuerpo.Length;

        var reloj = System.Diagnostics.Stopwatch.StartNew();
        using (Stream salida = pedido.GetRequestStream()) salida.Write(cuerpo, 0, cuerpo.Length);
        HttpWebResponse respuesta;
        try
        {
            respuesta = (HttpWebResponse)pedido.GetResponse();
        }
        catch (WebException error) when (error.Response != null)
        {
            respuesta = (HttpWebResponse)error.Response; // un SOAP Fault llega con código 500 y se lee igual
        }
        using (respuesta)
        using (var lector = new StreamReader(respuesta.GetResponseStream(), Encoding.UTF8))
        {
            resultado.CodigoHttp = (int)respuesta.StatusCode;
            resultado.SoapRecibido = lector.ReadToEnd();
        }
        resultado.Milisegundos = reloj.ElapsedMilliseconds;
        resultado.Respuesta = LeerRespuesta(resultado.SoapRecibido, pMetodo);
        return resultado;
    }

    // <RecibirVentasResult><Lote/><Estado/><Aceptados/><Rechazados/><Errores><ErrorIntegracion>...</ErrorIntegracion></Errores></RecibirVentasResult>
    private static RespuestaIntegracion LeerRespuesta(string pSoap, string pMetodo)
    {
        XDocument documento;
        try
        {
            documento = XDocument.Load(XmlReader.Create(new StringReader(pSoap), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }));
        }
        catch (XmlException)
        {
            return null;
        }
        XElement resultado = documento.Descendants(SERVICIO + (pMetodo + "Result")).FirstOrDefault();
        if (resultado == null) return null;
        var respuesta = new RespuestaIntegracion
        {
            Lote = Entero(resultado, "Lote"),
            Estado = (string)resultado.Element(SERVICIO + "Estado") ?? "",
            Aceptados = Entero(resultado, "Aceptados"),
            Rechazados = Entero(resultado, "Rechazados")
        };
        XElement errores = resultado.Element(SERVICIO + "Errores");
        if (errores != null)
        {
            foreach (XElement error in errores.Elements(SERVICIO + "ErrorIntegracion"))
            {
                XElement parametros = error.Element(SERVICIO + "Parametros");
                respuesta.Errores.Add(new ErrorIntegracion
                {
                    Fila = Entero(error, "Fila"),
                    Clave = (string)error.Element(SERVICIO + "Clave") ?? "",
                    Parametros = parametros == null ? new List<string>() : parametros.Elements().Select(p => p.Value).ToList()
                });
            }
        }
        return respuesta;
    }
    private static int Entero(XElement pPadre, string pNombre)
    {
        int valor;
        return int.TryParse((string)pPadre.Element(SERVICIO + pNombre), out valor) ? valor : 0;
    }

    // Certificado válido: se acepta. Con el certificado de desarrollo de IIS Express (no es de una autoridad reconocida)
    // se acepta solo si el web service está en esta misma máquina; en un servidor publicado se usa un certificado válido.
    private static bool ValidarCertificado(object pRemitente, X509Certificate pCertificado, X509Chain pCadena, SslPolicyErrors pErrores)
    {
        if (pErrores == SslPolicyErrors.None) return true;
        var pedido = pRemitente as HttpWebRequest;
        string host = pedido == null ? "" : pedido.RequestUri.Host;
        return host == "localhost" || host == "127.0.0.1";
    }
}
