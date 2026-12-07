using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using System.Xml.Linq;
using BE;
using BLL;
using SERVICIO.Logica;

public partial class PaginaIntegracion : PaginaSegura
{
    protected override string PermisoRequerido
    {
        get { return PermisoNombres.GestionarIntegracion; }
    }
    protected override string ClaveTitulo
    {
        get { return "integracion.titulo"; }
    }
    private const int ERRORES_A_MOSTRAR = 10;
    private const int LINEAS_XML_A_MOSTRAR = 40;
    private const string VS_ENVIOS_VIVO = "EnviosVivo";
    // La clave recién generada pasa por la sesión una sola vez (ver btnGenerarClave_Click)
    private const string SESION_CLAVE_NUEVA = "IntegracionClaveNueva";

    private LocalBLL localBLL = new LocalBLL();
    private IntegracionBLL integracionBLL = new IntegracionBLL();
    private ImportacionBLL importacionBLL = new ImportacionBLL();

    private int CodigoLocalActual
    {
        get { return string.IsNullOrEmpty(ddlLocal.SelectedValue) ? 0 : int.Parse(ddlLocal.SelectedValue); }
    }
    private string DireccionServicio
    {
        get { return Request.Url.GetLeftPart(UriPartial.Authority) + ResolveUrl("~/IntegracionWS.asmx"); }
    }

    protected void Page_Load(object sender, EventArgs e)
    {
        tbHasta.Attributes["max"] = DateTime.Today.ToString("yyyy-MM-dd");
        tbDesde.Attributes["max"] = DateTime.Today.ToString("yyyy-MM-dd");
        if (!IsPostBack)
        {
            tbDireccion.Text = DireccionServicio;
            lnkWsdl.NavigateUrl = "~/IntegracionWS.asmx?WSDL";
            tbDesde.Text = DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd");
            tbHasta.Text = DateTime.Today.ToString("yyyy-MM-dd");
            CargarLocales();
            ListItem localPedido = ddlLocal.Items.FindByValue(Request.QueryString["local"] ?? "");
            if (localPedido != null) ddlLocal.SelectedValue = localPedido.Value;
            ActualizarVistas();
            MostrarClaveNueva();
        }
        btnCopiarClave.Attributes["data-copiado"] = Traducir("integracion.copiada");
    }

    #region Funciones
    private void CargarLocales()
    {
        ddlLocal.Items.Clear();
        foreach (LocalListado local in localBLL.ObtenerLocalesListado("", null, "Activo"))
        {
            ddlLocal.Items.Add(new ListItem(local.Nombre, local.CodigoLocal.ToString()));
        }
    }
    private void ActualizarVistas()
    {
        bool hayLocal = CodigoLocalActual > 0;
        btnGenerarClave.Enabled = hayLocal;
        btnEnviar.Enabled = hayLocal;
        btnIniciarVivo.Enabled = hayLocal;
        if (!hayLocal)
        {
            lblEstadoClave.Text = HttpUtility.HtmlEncode(Traducir("integracion.sinLocal"));
            lblEstadoClave.CssClass = "etiqueta etiqueta-inactivo";
            CargarLotes();
            return;
        }
        MostrarEstadoClave();
        CargarLotes();
    }
    // Se muestra una sola vez: se saca de la sesión al mostrarla, así recargar la página (F5) ya no la muestra
    private void MostrarClaveNueva()
    {
        string clave = Session[SESION_CLAVE_NUEVA] as string;
        if (clave == null) return;
        Session.Remove(SESION_CLAVE_NUEVA);
        tbClaveNueva.Text = clave;
        tbClaveSimulador.Text = clave; // el simulador queda listo para enviar con la clave nueva
        pnlClaveNueva.Visible = true;
        MostrarMensaje(Traducir("integracion.msgClaveGenerada"), true);
    }
    private void MostrarEstadoClave()
    {
        EstadoClaveIntegracion estado = integracionBLL.ObtenerEstadoClave(CodigoLocalActual);
        lblEstadoClave.Text = HttpUtility.HtmlEncode(estado.Generada
            ? Traducir("integracion.claveGenerada", estado.FechaGeneracion.Value.ToString("dd/MM/yyyy HH:mm"))
            : Traducir("integracion.claveNoGenerada"));
        lblEstadoClave.CssClass = estado.Generada ? "etiqueta etiqueta-activo" : "etiqueta etiqueta-inactivo";
        btnGenerarClave.Text = Traducir(estado.Generada ? "integracion.btnRegenerar" : "integracion.btnGenerar");
        // Regenerar deja sin efecto la clave anterior: se pide confirmación
        btnGenerarClave.OnClientClick = estado.Generada
            ? "return confirm(" + HttpUtility.JavaScriptStringEncode(Traducir("integracion.confirmarRegenerar"), true) + ");"
            : "";
    }
    private void CargarLotes()
    {
        List<ImportacionBE> lotes = CodigoLocalActual > 0 ? importacionBLL.ObtenerImportacionesPorLocal(CodigoLocalActual) : new List<ImportacionBE>();
        rptLotes.Visible = lotes.Count > 0;
        lblSinLotes.Visible = lotes.Count == 0;
        rptLotes.DataSource = lotes;
        rptLotes.DataBind();
    }
    // Rechazados y, si hay, la lista de errores guardados del lote (desplegable)
    protected string MostrarRechazados(object pLote)
    {
        ImportacionBE lote = (ImportacionBE)pLote;
        if (lote.MetodoIntegracion == null) return "-";
        if (lote.Rechazados == 0) return "0";
        List<ErrorIntegracion> errores = IntegracionBLL.LeerErroresGuardados(lote.ErroresIntegracion);
        var sb = new StringBuilder();
        sb.Append("<details class=\"int-errores-lote\"><summary>").Append(lote.Rechazados).Append("</summary><ul>");
        foreach (ErrorIntegracion error in errores.Take(ERRORES_A_MOSTRAR)) sb.Append("<li>").Append(HttpUtility.HtmlEncode(TraducirErrorIntegracion(error))).Append("</li>");
        sb.Append("</ul></details>");
        return sb.ToString();
    }
    private string TraducirErrorIntegracion(ErrorIntegracion pError)
    {
        string texto = Traducir(pError.Clave, pError.Parametros.Cast<object>().ToArray());
        return pError.Fila > 0 ? Traducir("importar.fila", pError.Fila) + ": " + texto : texto;
    }
    private void MostrarMensaje(string pTexto, bool pEsExito)
    {
        lblMensaje.Text = HttpUtility.HtmlEncode(pTexto);
        lblMensaje.CssClass = pEsExito ? "mensaje" : "mensaje mensaje-error";
        lblMensaje.Visible = true;
    }
    private void MostrarErrorSimulador(string pTexto)
    {
        lblMensajeSimulador.Text = HttpUtility.HtmlEncode(pTexto);
        lblMensajeSimulador.Visible = true;
    }
    private OpcionesSimulacion LeerOpciones(DateTime? pTramoEnVivo)
    {
        int tickets;
        DateTime desde, hasta;
        if (!int.TryParse(tbTickets.Text, out tickets)) tickets = 0;
        if (!DateTime.TryParseExact(tbDesde.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out desde)) desde = DateTime.Today;
        if (!DateTime.TryParseExact(tbHasta.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out hasta)) hasta = DateTime.Today;
        return new OpcionesSimulacion
        {
            CodigoLocal = CodigoLocalActual,
            Desde = desde,
            Hasta = hasta,
            TicketsPorDia = tickets,
            EnviarVentas = chkVentas.Checked,
            EnviarStock = chkStock.Checked,
            EnviarConteos = chkConteos.Checked,
            TramoEnVivo = pTramoEnVivo
        };
    }

    // Genera los datos con el simulador y los manda al web service, uno por tipo. Devuelve false si no se pudo enviar.
    private bool GenerarYEnviar(DateTime? pTramoEnVivo)
    {
        string clave = tbClaveSimulador.Text.Trim();
        if (clave == "")
        {
            MostrarErrorSimulador(Traducir("integracion.errSinClaveSimulador"));
            return false;
        }
        SimulacionPos simulacion;
        try
        {
            simulacion = new SimuladorPosBLL().Generar(LeerOpciones(pTramoEnVivo));
        }
        catch (ExcepcionTraducible error)
        {
            MostrarErrorSimulador(TraducirError(error));
            return false;
        }
        var envios = new List<Tuple<string, string, int>>();
        if (simulacion.XmlVentas != null) envios.Add(Tuple.Create(IntegracionBLL.METODO_VENTAS, simulacion.XmlVentas, simulacion.RegistrosVentas));
        if (simulacion.XmlStock != null) envios.Add(Tuple.Create(IntegracionBLL.METODO_STOCK, simulacion.XmlStock, simulacion.RegistrosStock));
        if (simulacion.XmlConteos != null) envios.Add(Tuple.Create(IntegracionBLL.METODO_CONTEOS, simulacion.XmlConteos, simulacion.RegistrosConteos));

        var html = new StringBuilder();
        html.Append("<p class=\"int-resumen\">").Append(HttpUtility.HtmlEncode(Traducir("integracion.resumenSimulacion", simulacion.Tickets, DateTime.Now.ToString("HH:mm:ss")))).Append("</p>");
        if (chkStock.Checked && simulacion.XmlStock == null)
            html.Append("<p class=\"texto-secundario\">").Append(HttpUtility.HtmlEncode(Traducir("integracion.sinStockParaEnviar"))).Append("</p>");
        var cliente = new ClienteIntegracion(DireccionServicio);
        bool algunoEnviado = false;
        foreach (var envio in envios)
        {
            if (envio.Item3 == 0)
            {
                html.Append(TarjetaSinDatos(envio.Item1));
                continue;
            }
            try
            {
                html.Append(TarjetaEnvio(envio.Item1, envio.Item2, envio.Item3, cliente.Enviar(envio.Item1, clave, envio.Item2)));
                algunoEnviado = true;
            }
            catch (WebException error)
            {
                MostrarErrorSimulador(Traducir("integracion.errConexion", error.Message));
                return false;
            }
        }
        litResultados.Text = html.ToString();
        pnlResultados.Visible = true;
        CargarLotes();
        return algunoEnviado || envios.Count > 0;
    }

    private string TarjetaSinDatos(string pMetodo)
    {
        return "<div class=\"int-envio\"><div class=\"int-envio-titulo\"><strong>" + HttpUtility.HtmlEncode(pMetodo) + "</strong> <span class=\"etiqueta etiqueta-info\">"
             + HttpUtility.HtmlEncode(Traducir("integracion.sinDatosTramo")) + "</span></div></div>";
    }
    // Resultado de un envío: estado, lote, aceptados y rechazados, errores, y el XML y la respuesta SOAP (desplegables)
    private string TarjetaEnvio(string pMetodo, string pXml, int pRegistros, ClienteIntegracion.ResultadoEnvio pResultado)
    {
        RespuestaIntegracion respuesta = pResultado.Respuesta;
        string estado = respuesta?.Estado ?? RespuestaIntegracion.ESTADO_RECHAZADO;
        string clase = estado == RespuestaIntegracion.ESTADO_ACEPTADO ? "etiqueta-activo" : estado == RespuestaIntegracion.ESTADO_PARCIAL ? "etiqueta-info" : "etiqueta-inactivo";
        var sb = new StringBuilder();
        sb.Append("<div class=\"int-envio\">");
        sb.Append("<div class=\"int-envio-titulo\"><strong>").Append(HttpUtility.HtmlEncode(pMetodo)).Append("</strong> <span class=\"etiqueta ").Append(clase).Append("\">")
          .Append(HttpUtility.HtmlEncode(TraducirValor(estado))).Append("</span></div>");
        if (respuesta == null)
        {
            sb.Append("<p class=\"mensaje mensaje-error\">").Append(HttpUtility.HtmlEncode(Traducir("integracion.errRespuesta", pResultado.CodigoHttp))).Append("</p>");
        }
        else
        {
            sb.Append("<p class=\"int-envio-datos\">").Append(HttpUtility.HtmlEncode(Traducir("integracion.datosEnvio",
                pRegistros, respuesta.Lote > 0 ? "#" + respuesta.Lote : "-", respuesta.Aceptados, respuesta.Rechazados, pResultado.Milisegundos))).Append("</p>");
            if (respuesta.Errores.Count > 0)
            {
                sb.Append("<ul class=\"int-errores\">");
                foreach (ErrorIntegracion error in respuesta.Errores.Take(ERRORES_A_MOSTRAR)) sb.Append("<li>").Append(HttpUtility.HtmlEncode(TraducirErrorIntegracion(error))).Append("</li>");
                sb.Append("</ul>");
                if (respuesta.Errores.Count > ERRORES_A_MOSTRAR)
                    sb.Append("<p class=\"texto-secundario\">").Append(HttpUtility.HtmlEncode(Traducir("importar.masErrores", respuesta.Errores.Count - ERRORES_A_MOSTRAR))).Append("</p>");
            }
        }
        sb.Append("<details><summary>").Append(HttpUtility.HtmlEncode(Traducir("integracion.verXmlEnviado"))).Append("</summary><pre class=\"int-xml\">")
          .Append(HttpUtility.HtmlEncode(Recortar(pXml))).Append("</pre></details>");
        sb.Append("<details><summary>").Append(HttpUtility.HtmlEncode(Traducir("integracion.verRespuesta"))).Append("</summary><pre class=\"int-xml\">")
          .Append(HttpUtility.HtmlEncode(Recortar(Formatear(pResultado.SoapRecibido)))).Append("</pre></details>");
        sb.Append("</div>");
        return sb.ToString();
    }
    private string Recortar(string pTexto)
    {
        string[] lineas = (pTexto ?? "").Replace("\r\n", "\n").Split('\n');
        if (lineas.Length <= LINEAS_XML_A_MOSTRAR) return string.Join("\n", lineas);
        return string.Join("\n", lineas.Take(LINEAS_XML_A_MOSTRAR)) + "\n" + Traducir("integracion.lineasMas", lineas.Length - LINEAS_XML_A_MOSTRAR);
    }
    private static string Formatear(string pXml)
    {
        try
        {
            return XDocument.Parse(pXml).ToString();
        }
        catch (Exception)
        {
            return pXml;
        }
    }
    private void MostrarEstadoVivo()
    {
        int envios = ViewState[VS_ENVIOS_VIVO] == null ? 0 : (int)ViewState[VS_ENVIOS_VIVO];
        lblVivo.Text = HttpUtility.HtmlEncode(Traducir("integracion.estadoVivo", envios, DateTime.Now.ToString("HH:mm:ss")));
        lblVivo.Visible = true;
    }
    private void CambiarModoVivo(bool pActivo)
    {
        tmrVivo.Enabled = pActivo;
        btnIniciarVivo.Visible = !pActivo;
        btnDetenerVivo.Visible = pActivo;
        btnEnviar.Enabled = !pActivo;
        if (!pActivo) lblVivo.Visible = false;
    }
    #endregion

    #region Eventos
    protected void ddlLocal_SelectedIndexChanged(object sender, EventArgs e)
    {
        pnlClaveNueva.Visible = false;
        pnlResultados.Visible = false;
        CambiarModoVivo(false); // el modo en vivo es de un local: al cambiar de local se detiene
        ActualizarVistas();
    }
    protected void btnGenerarClave_Click(object sender, EventArgs e)
    {
        if (CodigoLocalActual == 0) return;
        string clave;
        try
        {
            clave = integracionBLL.GenerarClave(CodigoLocalActual);
        }
        catch (ExcepcionTraducible error)
        {
            MostrarMensaje(TraducirError(error), false);
            MostrarEstadoClave();
            return;
        }
        // Post/Redirect/Get: se redirige a la misma página con un GET. Si no, recargar la página (F5) reenviaría el
        // formulario y generaría otra clave sin pedir confirmación. La clave viaja en la sesión y se muestra una sola vez.
        Session[SESION_CLAVE_NUEVA] = clave;
        Response.Redirect("~/PaginaIntegracion.aspx?local=" + CodigoLocalActual, false);
        Context.ApplicationInstance.CompleteRequest();
    }
    protected void btnEnviar_Click(object sender, EventArgs e)
    {
        GenerarYEnviar(null);
    }
    protected void btnIniciarVivo_Click(object sender, EventArgs e)
    {
        ViewState[VS_ENVIOS_VIVO] = 0;
        if (!GenerarYEnviar(DateTime.Now)) return;
        ViewState[VS_ENVIOS_VIVO] = 1;
        CambiarModoVivo(true);
        MostrarEstadoVivo();
    }
    protected void tmrVivo_Tick(object sender, EventArgs e)
    {
        if (!GenerarYEnviar(DateTime.Now))
        {
            CambiarModoVivo(false); // ante un error se detiene, así no se repite cada 10 segundos
            return;
        }
        ViewState[VS_ENVIOS_VIVO] = (ViewState[VS_ENVIOS_VIVO] == null ? 0 : (int)ViewState[VS_ENVIOS_VIVO]) + 1;
        MostrarEstadoVivo();
    }
    protected void btnDetenerVivo_Click(object sender, EventArgs e)
    {
        CambiarModoVivo(false);
    }
    protected void rptLotes_ItemCommand(object source, RepeaterCommandEventArgs e)
    {
        if (e.CommandName != "Deshacer") return;
        try
        {
            int borrados = importacionBLL.DeshacerImportacion(int.Parse(e.CommandArgument.ToString()));
            lblMensajeLotes.Text = HttpUtility.HtmlEncode(Traducir("integracion.msgDeshecho", borrados));
            lblMensajeLotes.CssClass = "mensaje";
        }
        catch (ExcepcionTraducible error)
        {
            lblMensajeLotes.Text = HttpUtility.HtmlEncode(TraducirError(error));
            lblMensajeLotes.CssClass = "mensaje mensaje-error";
        }
        lblMensajeLotes.Visible = true;
        CargarLotes();
    }
    #endregion
}
