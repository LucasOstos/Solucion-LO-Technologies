using System;
using System.Web.Services;
using BE;
using BLL;

/// <summary>
/// Web service que recibe los datos del sistema de punto de venta del cliente (ventas, stock y conteos de personas).
/// Cada método recibe la clave de integración de la empresa y un XML con el formato de Esquemas/Ventas.xsd,
/// Esquemas/Stock.xsd o Esquemas/Conteos.xsd (con el atributo codigoLocal en la raíz).
/// Devuelve el número de lote, los registros aceptados y rechazados, y los errores con su clave de traducción.
/// No usa la sesión: la empresa se identifica por la clave. Se publica por HTTPS (ver RedireccionHttps).
/// En el proyecto lo llama el sistema de punto de venta simulado de la pantalla Integración (App_Code/ClienteIntegracion.cs).
/// </summary>
[WebService(Namespace = IntegracionWS.ESPACIO_NOMBRES, Description = "Integración de LO Technologies con el sistema de punto de venta")]
[WebServiceBinding(ConformsTo = WsiProfiles.BasicProfile1_1)]
public class IntegracionWS : WebService
{
    public const string ESPACIO_NOMBRES = "http://lotechnologies.com/integracion";

    [WebMethod(Description = "Recibe ventas: XML <Ventas codigoLocal=\"...\"><Venta codigo=\"PROD-001\" fecha=\"AAAA-MM-DD\" cantidad=\"1\" importe=\"0.00\"/></Ventas>")]
    public RespuestaIntegracion RecibirVentas(string claveIntegracion, string xml)
    {
        return Ejecutar(() => new IntegracionBLL().RecibirVentas(claveIntegracion, xml));
    }

    [WebMethod(Description = "Recibe el stock al cierre: XML <Stock codigoLocal=\"...\"><Producto codigo=\"PROD-001\" cantidad=\"10\" minimo=\"5\" maximo=\"50\"/></Stock>")]
    public RespuestaIntegracion RecibirStock(string claveIntegracion, string xml)
    {
        return Ejecutar(() => new IntegracionBLL().RecibirStock(claveIntegracion, xml));
    }

    [WebMethod(Description = "Recibe conteos de personas: XML <Conteos codigoLocal=\"...\"><Conteo sector=\"7\" fechaHora=\"AAAA-MM-DDThh:mm:ss\" personas=\"10\"/></Conteos> (sin sector = entrada)")]
    public RespuestaIntegracion RecibirConteos(string claveIntegracion, string xml)
    {
        return Ejecutar(() => new IntegracionBLL().RecibirConteos(claveIntegracion, xml));
    }

    // Un error inesperado (por ejemplo, la base no disponible) vuelve como respuesta rechazada, sin detalles internos
    private static RespuestaIntegracion Ejecutar(Func<RespuestaIntegracion> pAccion)
    {
        try
        {
            return pAccion();
        }
        catch (Exception error)
        {
            try
            {
                string detalle = error.Message.Length > 180 ? error.Message.Substring(0, 180) : error.Message;
                SERVICIO.Logica.SucesoServicio.Instancia.RegistrarSuceso(ImportacionBE.USUARIO_INTEGRACION, "Error al recibir datos por la integración — " + detalle, "Gestión operaciones", 3);
            }
            catch (Exception)
            {
                // Sin base disponible no hay dónde registrarlo
            }
            var respuesta = new RespuestaIntegracion { Estado = RespuestaIntegracion.ESTADO_RECHAZADO };
            respuesta.Errores.Add(new ErrorIntegracion { Fila = 0, Clave = "error.inesperado" });
            return respuesta;
        }
    }
}
