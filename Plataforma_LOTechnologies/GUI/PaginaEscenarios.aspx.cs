using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using BE;
using BLL;
using SERVICIO.Logica;

public partial class PaginaEscenarios : PaginaSegura
{
    protected override string PermisoRequerido
    {
        get { return PermisoNombres.GestionarEscenarios; }
    }
    protected override string ClaveTitulo
    {
        get { return "escenarios.titulo"; }
    }
    private LocalBLL localBLL = new LocalBLL();
    private SectorBLL sectorBLL = new SectorBLL();
    private EscenarioBLL escenarioBLL = new EscenarioBLL();
    private IndicadorBLL indicadorBLL = new IndicadorBLL();
    private LayoutBLL layoutBLL = new LayoutBLL();
    private PlanoBLL planoBLL = new PlanoBLL();
    private int CodigoLocalActual
    {
        get { return string.IsNullOrEmpty(ddlLocal.SelectedValue) ? 0 : int.Parse(ddlLocal.SelectedValue); }
    }
    protected void Page_Load(object sender, EventArgs e)
    {
        if (!IsPostBack)
        {
            CargarDropdownLocales();
            int codigoLocalQuery;
            if (int.TryParse(Request.QueryString["local"], out codigoLocalQuery) && ddlLocal.Items.FindByValue(codigoLocalQuery.ToString()) != null)
            {
                ddlLocal.SelectedValue = codigoLocalQuery.ToString();
            }
            CargarEscenarios();
            AbrirDesdeRecomendacion();
        }
    }
    #region Funciones
    private void AbrirDesdeRecomendacion()
    {
        int codigoSector;
        string accion = Request.QueryString["accion"];
        if (CodigoLocalActual == 0 || !int.TryParse(Request.QueryString["sector"], out codigoSector) || string.IsNullOrEmpty(accion)) return;
        SectorListado sector = sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual).FirstOrDefault(s => s.CodigoSector == codigoSector);
        if (sector == null) return;
        AbrirNuevoEscenario();
        if (pnlCambiosPlano.Visible)
        {
            // Con plano: la acción no se elige de una lista; se muestra como sugerencia para dibujarla
            // (salvo "Reubicar productos destacados", que no cambia el plano y se marca directamente)
            ListItem reubicar = cblReubicar.Items.FindByValue(codigoSector.ToString());
            if (accion == EscenarioBLL.ACCION_REUBICAR && reubicar != null) reubicar.Selected = true;
            else
            {
                lblSugerencia.Text = HttpUtility.HtmlEncode(Traducir("escenarios.sugerenciaRecomendacion", sector.Nombre + ": " + TraducirValor(accion)));
                lblSugerencia.Visible = true;
            }
            tbNombreEscenario.Text = $"{TraducirValor(accion)} - {sector.Nombre}";
            tbDescripcionEscenario.Text = Traducir("escenarios.desdeRecomendacion");
            return;
        }
        bool aplicado = false;
        foreach (RepeaterItem item in rptCambiosPorSector.Items)
        {
            var hfSector = (HiddenField)item.FindControl("hfCodigoSectorCambio");
            var ddlCambio = (DropDownList)item.FindControl("ddlCambioSector");
            if (hfSector != null && ddlCambio != null && hfSector.Value == codigoSector.ToString() && ddlCambio.Items.FindByValue(accion) != null)
            {
                ddlCambio.SelectedValue = accion;
                aplicado = true;
            }
        }
        if (!aplicado) return;
        tbNombreEscenario.Text = $"{TraducirValor(accion)} - {sector.Nombre}";
        tbDescripcionEscenario.Text = Traducir("escenarios.desdeRecomendacion");
    }
    private void CargarDropdownLocales()
    {
        List<LocalListado> locales = localBLL.ObtenerLocalesListado("", null, "Activo");
        ddlLocal.Items.Clear();
        foreach (LocalListado local in locales)
        {
            ddlLocal.Items.Add(new ListItem(local.Nombre, local.CodigoLocal.ToString()));
        }
    }
    private void CargarEscenarios()
    {
        pnlSituacionActual.Visible = false;
        if (CodigoLocalActual == 0)
        {
            rptEscenarios.Visible = false;
            lblSinEscenarios.Visible = true;
            return;
        }
        MostrarSituacionActual();
        List<EscenarioListado> escenarios = escenarioBLL.ObtenerEscenariosPorLocal(CodigoLocalActual);
        if (escenarios.Count == 0)
        {
            rptEscenarios.Visible = false;
            lblSinEscenarios.Visible = true;
        }
        else
        {
            rptEscenarios.Visible = true;
            lblSinEscenarios.Visible = false;
            CalcularEstimaciones(escenarios);
            rptEscenarios.DataSource = escenarios;
            rptEscenarios.DataBind();
        }
    }
    private List<IndicadorSectorListado> indicadoresReales;
    private List<IndicadorSectorListado> IndicadoresReales
    {
        get
        {
            if (indicadoresReales == null) indicadoresReales = indicadorBLL.CalcularIndicadoresPorSector(CodigoLocalActual, PeriodoDesde(1));
            return indicadoresReales;
        }
    }
    // Tarjeta de referencia: los valores reales del local (último mes), sin ningún cambio
    private void MostrarSituacionActual()
    {
        List<IndicadorSectorListado> reales = IndicadoresReales;
        if (reales.Count == 0) return;
        litPeriodoActual.Text = HttpUtility.HtmlEncode(Traducir("stock.rangoPeriodo", DescribirPeriodo(1)));
        litVentasActual.Text = reales.Sum(r => r.Ventas).ToString("$#,##0");
        litCirculacionActual.Text = reales.Average(r => r.Circulacion).ToString("0.#") + "%";
        litIndiceActual.Text = PanelCalculo.FormatearIndice(Math.Round(reales.Average(r => r.IndiceGlobal), 2));
        pnlSituacionActual.Visible = true;
    }
    // Ventas, circulación e índice global que tendría el local con los cambios de cada escenario, y cuánto cambian
    // contra la situación actual (los dos se calculan sobre el mismo período: la diferencia es solo el efecto de los cambios)
    private void CalcularEstimaciones(List<EscenarioListado> pEscenarios)
    {
        List<IndicadorSectorListado> reales = IndicadoresReales;
        litPanelesCalculo.Text = "";
        if (reales.Count == 0) return;
        decimal ventasActuales = reales.Sum(r => r.Ventas);
        decimal indiceActual = Math.Round(reales.Average(r => r.IndiceGlobal), 2);
        var paneles = new System.Text.StringBuilder();
        Func<string, object[], string> traducir = Traducir;
        foreach (EscenarioListado escenario in pEscenarios)
        {
            ResultadoAnalisis calculo;
            List<IndicadorSectorListado> proyectados = indicadorBLL.ProyectarIndicadores(CodigoLocalActual, reales, escenarioBLL.ObtenerCambiosPorEscenario(escenario.CodigoEscenario),
                                                                                         escenarioBLL.ObtenerPlanoEscenario(escenario.CodigoEscenario), out calculo);
            calculo.Codigo = "proyeccion-" + escenario.CodigoEscenario; // un panel por escenario
            paneles.Append(PanelCalculo.Generar(calculo, traducir));
            escenariosConCalculo.Add(escenario.CodigoEscenario);
            escenario.VentasEstimadas = proyectados.Sum(p => p.Ventas);
            escenario.CirculacionEstimada = Math.Round(proyectados.Average(p => p.Circulacion), 1);
            escenario.IndiceGlobalEstimado = Math.Round(proyectados.Average(p => p.IndiceGlobal), 2);
            escenario.VariacionVentas = IndicadorBLL.Variacion(escenario.VentasEstimadas, ventasActuales);
            escenario.VariacionIndice = escenario.IndiceGlobalEstimado - indiceActual;
        }
        litPanelesCalculo.Text = paneles.ToString();
    }
    private HashSet<int> escenariosConCalculo = new HashSet<int>();
    // "Ver cálculo" de la proyección: la cadena distancia → circulación → ventas/m² → ventas de ese escenario
    protected string BotonProyeccion(object pCodigoEscenario)
    {
        int codigo = Convert.ToInt32(pCodigoEscenario);
        return escenariosConCalculo.Contains(codigo) ? PanelCalculo.Boton("proyeccion-" + codigo, Traducir("calculo.verCalculo")) : "";
    }
    protected string MostrarVariacionPorcentaje(object pVariacion)
    {
        if (pVariacion == null) return "";
        decimal variacion = Convert.ToDecimal(pVariacion);
        return SpanVariacion(variacion, (variacion > 0 ? "+" : "") + variacion.ToString("0.#") + "%");
    }
    protected string MostrarVariacionPuntos(object pPuntos)
    {
        // El índice es un puntaje z: la variación se muestra en desvíos, con signo (+0,25)
        decimal puntos = pPuntos == null ? 0 : Convert.ToDecimal(pPuntos);
        return SpanVariacion(puntos, PanelCalculo.FormatearIndice(puntos));
    }
    // Verde si sube, rojo si baja; la flecha y el signo hacen que no dependa solo del color
    private string SpanVariacion(decimal pValor, string pTexto)
    {
        string clase = pValor > 0 ? "esc-variacion-sube" : pValor < 0 ? "esc-variacion-baja" : "esc-variacion-igual";
        string flecha = pValor > 0 ? "&#9650; " : pValor < 0 ? "&#9660; " : "= ";
        return "<span class='esc-variacion " + clase + "' title='" + HttpUtility.HtmlAttributeEncode(Traducir("escenarios.vsActual")) + "'>"
            + flecha + HttpUtility.HtmlEncode(pTexto) + "</span>";
    }
    protected string MostrarDelta(object pDelta)
    {
        decimal delta = pDelta == null ? 0 : Convert.ToDecimal(pDelta);
        return delta == 0 ? "-" : (delta > 0 ? "+" : "") + delta.ToString("0.#") + "%";
    }
    private void MostrarDetalleEscenario(int codigoEscenario)
    {
        EscenarioBE escenario = escenarioBLL.ObtenerEscenarioPorCodigo(codigoEscenario);
        List<EscenarioCambio> cambios = escenarioBLL.ObtenerCambiosPorEscenario(codigoEscenario);
        hfCodigoEscenarioDetalle.Value = escenario.CodigoEscenario.ToString();
        litNombreDetalleEscenario.Text = HttpUtility.HtmlEncode(escenario.Nombre);
        litEstadoDetalleEscenario.Text = TraducirValor(escenario.Estado);
        if (ddlEstadoDetalle.Items.FindByValue(escenario.Estado) != null) ddlEstadoDetalle.SelectedValue = escenario.Estado;
        litDescripcionDetalleEscenario.Text = string.IsNullOrEmpty(escenario.Descripcion) ? "-" : HttpUtility.HtmlEncode(escenario.Descripcion);
        litObjetivoDetalleEscenario.Text = string.IsNullOrEmpty(escenario.Objetivo) ? "-" : HttpUtility.HtmlEncode(escenario.Objetivo);
        LayoutBE layoutBase = escenario.CodigoLayout == null ? null : layoutBLL.ObtenerLayoutPorCodigo(escenario.CodigoLayout.Value);
        litLayoutDetalleEscenario.Text = HttpUtility.HtmlEncode(layoutBase?.Nombre ?? Traducir("escenarios.sinLayout"));
        PlanoLocal plano = escenarioBLL.ObtenerPlanoEscenario(codigoEscenario);
        pnlPlanoDetalle.Visible = plano != null;
        if (plano != null)
        {
            List<SectorMapa> datos = sectorBLL.ObtenerSectoresPorLocal(escenario.CodigoLocal)
                .Select(s => new SectorMapa { CodigoSector = s.CodigoSector, Nombre = s.Nombre, Ubicacion = s.Ubicacion }).ToList();
            litPlanoDetalle.Text = MapaLocal.GenerarPlano(plano, datos, Traducir, pColorPorSector: true);
        }
        if (cambios.Count == 0)
        {
            rptDetalleCambios.Visible = false;
            lblSinCambiosDetalle.Visible = true;
        }
        else
        {
            rptDetalleCambios.Visible = true;
            lblSinCambiosDetalle.Visible = false;
            rptDetalleCambios.DataSource = cambios;
            rptDetalleCambios.DataBind();
        }
        pnlDetalleEscenario.Style["display"] = "flex";
    }
    public string ObtenerClaseEstado(string estado)
    {
        switch (estado)
        {
            case "Base": return "esc-etiqueta-base";
            case "Activo": return "etiqueta-activo";
            case "En revisión": return "esc-etiqueta-en-revision";
            case "Aprobado": return "esc-etiqueta-aprobado";
            case "Borrador": return "esc-etiqueta-borrador";
            case "Descartado": return "esc-etiqueta-descartado";
            default: return "";
        }
    }
    protected string TraducirCambio(object descripcion)
    {
        string texto = descripcion == null ? "" : descripcion.ToString();
        int separador = texto.LastIndexOf(": ");
        if (separador < 0) return TraducirValor(texto);
        return texto.Substring(0, separador + 2) + TraducirValor(texto.Substring(separador + 2));
    }
    private void MostrarMensaje(string texto, bool esExito)
    {
        lblMensaje.Text = texto;
        lblMensaje.CssClass = esExito ? "mensaje" : "mensaje mensaje-error";
        lblMensaje.Visible = true;
    }
    #endregion

    protected void ddlLocal_SelectedIndexChanged(object sender, EventArgs e)
    {
        pnlCambiosPlano.Visible = false;
        hfPlano.Value = "";
        CargarEscenarios();
    }
    protected void btnNuevoEscenario_Click(object sender, EventArgs e)
    {
        if (CodigoLocalActual == 0)
        {
            MostrarMensaje(Traducir("stock.errSeleccionarLocal"), esExito: false);
            return;
        }
        AbrirNuevoEscenario();
    }
    private void AbrirNuevoEscenario()
    {
        tbNombreEscenario.Text = "";
        tbDescripcionEscenario.Text = "";
        tbObjetivoEscenario.Text = "";
        List<SectorListado> sectores = sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual);
        rptCambiosPorSector.DataSource = sectores;
        rptCambiosPorSector.DataBind();
        LayoutBE vigente = layoutBLL.ObtenerLayoutVigente(CodigoLocalActual);
        litLayoutBaseNuevo.Text = HttpUtility.HtmlEncode(vigente == null ? Traducir("escenarios.sinLayoutVigente") : Traducir("escenarios.layoutBaseNuevo", vigente.Nombre));
        // Si el layout vigente tiene plano dibujado, el escenario se dibuja sobre una copia; si no, se eligen acciones de la lista
        PlanoLocal planoVigente = planoBLL.ObtenerPlanoVigente(CodigoLocalActual);
        bool conPlano = planoVigente != null;
        pnlCambiosPlano.Visible = conPlano;
        pnlCambiosLista.Visible = !conPlano;
        pnlCajaEscenario.CssClass = conPlano ? "modal-caja modal-plano" : "modal-caja";
        lblSugerencia.Visible = false;
        if (conPlano)
        {
            hfPlano.Value = GeometriaPlano.Serializar(planoVigente);
            ConfigurarEditor(planoVigente, sectores);
            cblReubicar.Items.Clear();
            foreach (SectorListado sector in sectores.Where(s => s.Estado))
                cblReubicar.Items.Add(new ListItem(sector.Nombre, sector.CodigoSector.ToString()));
        }
        pnlModalEscenario.Style["display"] = "flex";
    }
    // Mismo editor que Layout y sectores, en modo escenario: tamaño fijo y comparación contra el plano vigente (data-vigente)
    private void ConfigurarEditor(PlanoLocal pPlanoVigente, List<SectorListado> pSectores)
    {
        HashSet<int> enElPlano = new HashSet<int>(pPlanoVigente.Celdas.Where(c => c.CodigoSector != null).Select(c => c.CodigoSector.Value));
        List<SectorListado> sectores = pSectores.Where(s => s.Estado || enElPlano.Contains(s.CodigoSector)).ToList();
        Dictionary<int, string> colores = MapaLocal.ColoresPorSector(pSectores.Select(s => s.CodigoSector));
        var json = new StringBuilder("[");
        for (int i = 0; i < sectores.Count; i++)
        {
            if (i > 0) json.Append(",");
            json.Append("{\"c\":").Append(sectores[i].CodigoSector)
                .Append(",\"n\":").Append(HttpUtility.JavaScriptStringEncode(sectores[i].Nombre, true))
                .Append(",\"col\":\"").Append(colores[sectores[i].CodigoSector]).Append("\"}");
        }
        json.Append("]");
        planoEditor.Attributes["data-sectores"] = json.ToString();
        planoEditor.Attributes["data-vigente"] = GeometriaPlano.Serializar(pPlanoVigente);
        var textos = new Dictionary<string, string>();
        foreach (string clave in new[] { "pasillo", "entrada", "cajas", "borrar", "vacia", "fila", "columna", "superficieDibujada", "sinDibujar",
                                         "avisoSinEntrada", "avisoSinAcceso", "cambiosTitulo", "sinCambiosPlano", "celdaCambiada", "restablecer", "avisoSectorQuitado" })
            textos[clave] = Traducir("plano." + clave);
        textos["moverFrente"] = TraducirValor(GeometriaPlano.ACCION_MOVER_FRENTE);
        textos["moverFondo"] = TraducirValor(GeometriaPlano.ACCION_MOVER_FONDO);
        textos["ampliar"] = TraducirValor(GeometriaPlano.ACCION_AMPLIAR);
        textos["reducir"] = TraducirValor(GeometriaPlano.ACCION_REDUCIR);
        planoEditor.Attributes["data-textos"] = "{" + string.Join(",", textos.Select(t =>
            HttpUtility.JavaScriptStringEncode(t.Key, true) + ":" + HttpUtility.JavaScriptStringEncode(t.Value, true))) + "}";
    }
    private void MostrarErroresPlano(List<string> pErrores)
    {
        lblErroresPlano.Text = string.Join("<br />", pErrores.Select(HttpUtility.HtmlEncode));
        lblErroresPlano.Visible = true;
        pnlModalEscenario.Style["display"] = "flex";
    }
    // Escenario dibujado: el plano propuesto y los sectores marcados para reubicar productos destacados
    private bool GuardarEscenarioConPlano(EscenarioBE pEscenario)
    {
        PlanoLocal plano = GeometriaPlano.Leer(hfPlano.Value);
        if (plano == null)
        {
            MostrarErroresPlano(new List<string> { Traducir("plano.errFormato") });
            return false;
        }
        List<ExcepcionTraducible> errores = planoBLL.Validar(plano, sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual));
        if (errores.Count > 0)
        {
            MostrarErroresPlano(errores.Select(TraducirError).ToList());
            return false;
        }
        List<int> reubicar = cblReubicar.Items.Cast<ListItem>().Where(i => i.Selected).Select(i => int.Parse(i.Value)).ToList();
        try
        {
            escenarioBLL.CrearEscenarioConPlano(pEscenario, plano, reubicar);
        }
        catch (ExcepcionTraducible error)
        {
            MostrarErroresPlano(new List<string> { TraducirError(error) });
            return false;
        }
        return true;
    }
    protected void btnCancelarEscenario_Click(object sender, EventArgs e)
    {
        pnlModalEscenario.Style["display"] = "none";
        pnlCambiosPlano.Visible = false;
        hfPlano.Value = "";
    }
    protected void btnGuardarEscenario_Click(object sender, EventArgs e)
    {
        if (!Page.IsValid)
        {
            pnlModalEscenario.Style["display"] = "flex";
            return;
        }
        EscenarioBE escenario = new EscenarioBE(CodigoLocalActual, tbNombreEscenario.Text.Trim(), tbDescripcionEscenario.Text.Trim(), tbObjetivoEscenario.Text.Trim(), DateTime.Now, "Borrador");
        if (pnlCambiosPlano.Visible)
        {
            if (!GuardarEscenarioConPlano(escenario)) return;
            CerrarModalNuevo();
            return;
        }
        Dictionary<string, string> nombresSector = sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual).ToDictionary(s => s.CodigoSector.ToString(), s => s.Nombre);
        var cambios = new List<EscenarioCambio>();
        foreach (RepeaterItem item in rptCambiosPorSector.Items)
        {
            var ddlCambio = (DropDownList)item.FindControl("ddlCambioSector");
            var hfSector = (HiddenField)item.FindControl("hfCodigoSectorCambio");
            string nombreSector;
            if (ddlCambio != null && !string.IsNullOrEmpty(ddlCambio.SelectedValue)
                && hfSector != null && nombresSector.TryGetValue(hfSector.Value, out nombreSector))
            {
                cambios.Add(new EscenarioCambio
                {
                    TipoCambio = "Modificación de sector",
                    Descripcion = $"{nombreSector}: {ddlCambio.SelectedValue}",
                    CodigoSector = int.Parse(hfSector.Value),
                    Accion = ddlCambio.SelectedValue
                });
            }
        }
        try
        {
            escenarioBLL.CrearEscenario(escenario, cambios);
        }
        catch (ExcepcionTraducible error)
        {
            // Sin cambios o nombre repetido: el error se ve dentro del modal, que queda abierto con lo cargado
            lblMensajeModal.Text = TraducirError(error);
            lblMensajeModal.Visible = true;
            pnlModalEscenario.Style["display"] = "flex";
            return;
        }
        CerrarModalNuevo();
    }
    private void CerrarModalNuevo()
    {
        pnlModalEscenario.Style["display"] = "none";
        pnlCambiosPlano.Visible = false; // el editor no se vuelve a dibujar oculto en los próximos postbacks
        hfPlano.Value = "";
        MostrarMensaje(Traducir("escenarios.msgCreado"), esExito: true);
        CargarEscenarios();
    }
    protected void btnCambiarEstado_Click(object sender, EventArgs e)
    {
        int codigoEscenario;
        if (!int.TryParse(hfCodigoEscenarioDetalle.Value, out codigoEscenario)) return;
        escenarioBLL.CambiarEstado(codigoEscenario, ddlEstadoDetalle.SelectedValue);
        MostrarMensaje(Traducir("escenarios.msgEstado", TraducirValor(ddlEstadoDetalle.SelectedValue)), esExito: true);
        CargarEscenarios();
    }
    protected void rptEscenarios_ItemCommand(object source, RepeaterCommandEventArgs e)
    {
        int codigoEscenario = int.Parse(e.CommandArgument.ToString());
        switch (e.CommandName)
        {
            case "VerDetalle":
                MostrarDetalleEscenario(codigoEscenario);
                break;
            case "Comparar":
                Response.Redirect($"PaginaComparacionEscenarios.aspx?local={CodigoLocalActual}&escenarioA={codigoEscenario}");
                break;
            case "Eliminar":
                int comparaciones = escenarioBLL.EliminarEscenario(codigoEscenario);
                MostrarMensaje(comparaciones > 0 ? Traducir("escenarios.msgEliminadoComparaciones", comparaciones) : Traducir("escenarios.msgEliminado"), esExito: true);
                CargarEscenarios();
                break;
        }
    }    
}