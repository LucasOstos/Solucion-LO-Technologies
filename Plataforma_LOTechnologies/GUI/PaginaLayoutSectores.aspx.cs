using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using BE;
using BLL;
using SERVICIO.Logica;

public partial class PaginaLayoutSectores : PaginaSegura
{
    protected override string PermisoRequerido
    {
        get { return PermisoNombres.GestionarLayoutSectores; }
    }
    protected override string ClaveTitulo
    {
        get { return "layout.titulo"; }
    }
    private LocalBLL localBLL = new LocalBLL();
    private LayoutBLL layoutBLL = new LayoutBLL();
    private SectorBLL sectorBLL = new SectorBLL();
    private PlanoBLL planoBLL = new PlanoBLL();
    private CirculacionBLL circulacionBLL = new CirculacionBLL();
    private HashSet<int> layoutsConPlano = new HashSet<int>();
    private int CodigoLocalActual
    {
        get { return (int)(ViewState["CodigoLocalActual"] ?? 0); }
        set { ViewState["CodigoLocalActual"] = value; }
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
            CodigoLocalActual = string.IsNullOrEmpty(ddlLocal.SelectedValue) ? 0 : int.Parse(ddlLocal.SelectedValue);
            CargarLayouts();
            CargarSectores();
        }
        else if (pnlEditorPlano.Visible)
        {
            // La paleta del editor (sectores, colores y textos) viaja en atributos que no se guardan entre postbacks
            ConfigurarEditor();
        }
    }

    #region Funciones
    private void CargarDropdownLocales()
    {
        List<LocalListado> locales = localBLL.ObtenerLocalesListado("", null, "Activo");
        ddlLocal.Items.Clear();
        foreach (LocalListado local in locales)
        {
            ddlLocal.Items.Add(new ListItem(local.Nombre, local.CodigoLocal.ToString()));
        }
    }
    private void CargarLayouts()
    {
        List<LayoutBE> layouts = CodigoLocalActual == 0 ? new List<LayoutBE>() : layoutBLL.ObtenerLayoutsPorLocal(CodigoLocalActual);
        layoutsConPlano = CodigoLocalActual == 0 ? new HashSet<int>() : planoBLL.ObtenerLayoutsConPlano(CodigoLocalActual);
        if (layouts.Count == 0)
        {
            rptLayouts.Visible = false;
            lblSinLayouts.Visible = true;
        }
        else
        {
            rptLayouts.Visible = true;
            lblSinLayouts.Visible = false;
            rptLayouts.DataSource = layouts;
            rptLayouts.DataBind();
        }
    }
    // "Plano dibujado" para los layouts nuevos; nombre y tamaño del archivo para los cargados como imagen o PDF
    protected string DescribirLayout(object pDato)
    {
        LayoutBE layout = pDato as LayoutBE;
        if (layout == null) return "";
        if (layoutsConPlano.Contains(layout.CodigoLayout)) return HttpUtility.HtmlEncode(Traducir("plano.dibujado"));
        return HttpUtility.HtmlEncode(layout.NombreArchivo + " · " + layout.TamanioArchivo);
    }
    private void CargarSectores()
    {
        List<SectorListado> sectores = CodigoLocalActual == 0 ? new List<SectorListado>() : sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual);
        MostrarMapaSectores(sectores);
        if (sectores.Count == 0)
        {
            rptSectores.Visible = false;
            lblSinSectores.Visible = true;
        }
        else
        {
            rptSectores.Visible = true;
            lblSinSectores.Visible = false;
            rptSectores.DataSource = sectores;
            rptSectores.DataBind();
        }
    }
    public string ObtenerClaseEstadoLayout(string estado)
    {
        switch (estado)
        {
            case "Activo": return "etiqueta-activo";
            case "Inactivo": return "etiqueta-inactivo";
            case "Borrador": return "etiqueta-info";
            default: return "";
        }
    }
    private void MostrarMensaje(string texto, bool esExito)
    {
        lblMensaje.Text = texto;
        lblMensaje.CssClass = esExito ? "mensaje" : "mensaje mensaje-error";
        lblMensaje.Visible = true;
    }
    private void MostrarDetalleLayout(int codigoLayout)
    {
        LayoutBE layout = layoutBLL.ObtenerLayoutPorCodigo(codigoLayout);
        litNombreDetalle.Text = HttpUtility.HtmlEncode(layout.Nombre);
        litFechaDetalle.Text = layout.Fecha.ToString("dd/MM/yyyy");
        litEstadoDetalle.Text = TraducirValor(layout.Estado);
        litDescripcionDetalle.Text = HttpUtility.HtmlEncode(layout.Descripcion);
        phPreview.Controls.Clear();
        PlanoLocal plano = planoBLL.ObtenerPlano(codigoLayout);
        if (plano != null)
        {
            // Plano dibujado: cada sector con su color
            phPreview.Controls.Add(new LiteralControl(MapaLocal.GenerarPlano(plano, DatosSectoresSinValor(), Traducir, pColorPorSector: true)));
        }
        else if (!string.IsNullOrEmpty(layout.NombreArchivo))
        {
            // Layout anterior cargado como archivo
            string ruta = $"~/Subidas/Layouts/{layout.NombreArchivo}";
            if (layout.NombreArchivo.ToLower().EndsWith(".pdf"))
            {
                phPreview.Controls.Add(new LiteralControl(
                    $"<a href='{ResolveUrl(ruta)}' target='_blank'>{HttpUtility.HtmlEncode(Traducir("layout.abrirPdf"))}</a>"));
            }
            else
            {
                phPreview.Controls.Add(new Image { ImageUrl = ResolveUrl(ruta), CssClass = "et-preview-imagen", AlternateText = layout.Nombre });
            }
        }
        pnlDetalleLayout.Style["display"] = "flex";
    }
    private List<SectorMapa> DatosSectoresSinValor()
    {
        return sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual).Select(s => new SectorMapa { CodigoSector = s.CodigoSector, Nombre = s.Nombre, Ubicacion = s.Ubicacion }).ToList();
    }
    // Mapa del local con la circulación estimada de cada sector: sobre el plano dibujado si existe, si no sobre la imagen
    private void MostrarMapaSectores(List<SectorListado> sectores)
    {
        pnlMapaSectores.Visible = sectores.Count > 0;
        if (sectores.Count == 0) return;
        List<SectorMapa> datos = sectores.Select(s => new SectorMapa
        {
            CodigoSector = s.CodigoSector,
            Nombre = s.Nombre,
            Ubicacion = s.Ubicacion,
            Valor = s.Circulacion,
            ValorTexto = MapaLocal.FormatearPorcentaje(s.Circulacion)
        }).ToList();
        PlanoLocal plano = planoBLL.ObtenerPlanoVigente(CodigoLocalActual);
        if (plano != null)
        {
            litMapaSectores.Text = MapaLocal.GenerarPlano(plano, datos, Traducir);
            return;
        }
        LayoutBE vigente = layoutBLL.ObtenerLayoutVigente(CodigoLocalActual);
        litMapaSectores.Text = MapaLocal.Generar(MapaLocal.ObtenerUrlImagen(vigente, ResolveUrl), vigente?.Nombre, datos, Traducir);
    }
    #endregion

    #region Editor del plano
    private void AbrirEditor(LayoutBE pLayout, PlanoLocal pPlano)
    {
        bool esNuevo = pLayout == null;
        hfCodigoLayoutEditor.Value = esNuevo ? "0" : pLayout.CodigoLayout.ToString();
        litTituloEditor.Text = HttpUtility.HtmlEncode(Traducir(esNuevo ? "plano.tituloNuevo" : "plano.tituloEditar"));
        tbNombreLayout.Text = esNuevo ? "" : pLayout.Nombre;
        tbFechaLayout.Text = (esNuevo ? DateTime.Today : pLayout.Fecha).ToString("yyyy-MM-dd");
        string estado = esNuevo ? LayoutBLL.ESTADO_VIGENTE : pLayout.Estado;
        if (ddlEstadoLayout.Items.FindByValue(estado) != null) ddlEstadoLayout.SelectedValue = estado;
        tbDescripcionLayout.Text = esNuevo ? "" : pLayout.Descripcion;
        hfPlano.Value = GeometriaPlano.Serializar(pPlano);
        pnlEditorPlano.Visible = true;
        ConfigurarEditor();
    }
    // Sectores activos (con su color) y textos traducidos para el editor en JavaScript
    private void ConfigurarEditor()
    {
        List<SectorListado> sectores = sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual).Where(s => s.Estado).ToList();
        Dictionary<int, string> colores = MapaLocal.ColoresPorSector(sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual).Select(s => s.CodigoSector));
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

        string[] claves = { "pasillo", "entrada", "cajas", "borrar", "vacia", "fila", "columna", "superficieDibujada", "sinDibujar", "avisoSinEntrada", "avisoSinAcceso" };
        planoEditor.Attributes["data-textos"] = "{" + string.Join(",", claves.Select(c =>
            HttpUtility.JavaScriptStringEncode(c, true) + ":" + HttpUtility.JavaScriptStringEncode(Traducir("plano." + c), true))) + "}";
    }
    private void CerrarEditor()
    {
        pnlEditorPlano.Visible = false;
        hfPlano.Value = "";
    }
    protected void btnCargarLayout_Click(object sender, EventArgs e)
    {
        if (CodigoLocalActual == 0) return;
        AbrirEditor(null, planoBLL.CrearPlanoInicial(CodigoLocalActual));
    }
    protected void btnCancelarPlano_Click(object sender, EventArgs e)
    {
        CerrarEditor();
    }
    protected void btnGuardarPlano_Click(object sender, EventArgs e)
    {
        if (!Page.IsValid) return;
        PlanoLocal plano = GeometriaPlano.Leer(hfPlano.Value);
        if (plano == null)
        {
            MostrarErroresPlano(new List<string> { Traducir("plano.errFormato") });
            return;
        }
        List<SectorListado> sectores = sectorBLL.ObtenerSectoresPorLocal(CodigoLocalActual);
        List<ExcepcionTraducible> errores = planoBLL.Validar(plano, sectores);
        if (errores.Count > 0)
        {
            MostrarErroresPlano(errores.Select(TraducirError).ToList());
            return;
        }
        DateTime fecha;
        if (!DateTime.TryParse(tbFechaLayout.Text, out fecha))
        {
            MostrarErroresPlano(new List<string> { Traducir("comun.completeDatos") });
            return;
        }
        var layout = new LayoutBE
        {
            CodigoLayout = int.Parse(hfCodigoLayoutEditor.Value),
            CodigoLocal = CodigoLocalActual,
            Nombre = tbNombreLayout.Text.Trim(),
            Descripcion = tbDescripcionLayout.Text.Trim(),
            Fecha = fecha,
            Estado = ddlEstadoLayout.SelectedValue
        };
        try
        {
            planoBLL.GuardarLayoutConPlano(layout, plano);
        }
        catch (ExcepcionTraducible error)
        {
            MostrarErroresPlano(new List<string> { TraducirError(error) });
            return;
        }
        CerrarEditor();
        List<string> sinDibujar = planoBLL.SectoresSinDibujar(plano, sectores);
        string mensaje = Traducir("plano.msgGuardado");
        if (sinDibujar.Count > 0) mensaje += " " + Traducir("plano.avisoGuardadoSinDibujar", string.Join(", ", sinDibujar));
        MostrarMensaje(mensaje, esExito: true);
        CargarLayouts();
        CargarSectores();
    }
    // Los errores se muestran arriba del editor, que queda abierto con lo dibujado
    private void MostrarErroresPlano(List<string> pErrores)
    {
        lblErroresPlano.Text = string.Join("<br />", pErrores.Select(m => HttpUtility.HtmlEncode(m)));
        lblErroresPlano.Visible = true;
        ConfigurarEditor();
    }
    #endregion

    protected void ddlLocal_SelectedIndexChanged(object sender, EventArgs e)
    {
        CodigoLocalActual = int.Parse(ddlLocal.SelectedValue);
        CerrarEditor();
        CargarLayouts();
        CargarSectores();
    }
    private bool TienePlanoVigente()
    {
        return CodigoLocalActual != 0 && planoBLL.ObtenerPlanoVigente(CodigoLocalActual) != null;
    }
    // Con plano vigente, la superficie y la ubicación salen del plano: no se cargan a mano.
    // Con conteos de personas de la integración, tampoco la circulación: se calcula con los conteos.
    private void ConfigurarCamposDelPlano()
    {
        bool tienePlano = TienePlanoVigente();
        tbSuperficieSector.Enabled = !tienePlano;
        ddlUbicacionSector.Enabled = !tienePlano;
        lblNotaPlano.Visible = tienePlano;
        bool tieneConteos = TieneConteos();
        tbCirculacionSector.Enabled = !tieneConteos;
        lblNotaConteos.Visible = tieneConteos;
    }
    private bool TieneConteos()
    {
        return CodigoLocalActual != 0 && circulacionBLL.TieneConteos(CodigoLocalActual);
    }
    protected void btnNuevoSector_Click(object sender, EventArgs e)
    {
        hfCodigoSector.Value = "";
        hfEsEdicionSector.Value = "false";
        litTituloModalSector.Text = Traducir("layout.btnNuevoSector");
        btnGuardarSector.Text = Traducir("layout.btnCrearSector");
        tbNombreSector.Text = "";
        tbCirculacionSector.Text = "";
        tbSuperficieSector.Text = "";
        ddlTipoSector.SelectedIndex = 0;
        ddlUbicacionSector.SelectedIndex = 0;
        tbDescripcionSector.Text = "";
        ConfigurarCamposDelPlano();
        pnlModalSector.Style["display"] = "flex";
    }
    protected void btnCancelarSector_Click(object sender, EventArgs e)
    {
        pnlModalSector.Style["display"] = "none";
    }
    protected void btnGuardarSector_Click(object sender, EventArgs e)
    {
        if (!Page.IsValid)
        {
            pnlModalSector.Style["display"] = "flex";
            return;
        }
        bool esEdicion = hfEsEdicionSector.Value == "true";
        decimal? circulacion = LeerDecimal(tbCirculacionSector.Text);
        decimal? superficie = LeerDecimal(tbSuperficieSector.Text);
        if (TieneConteos())
        {
            // Se conserva el valor guardado: al guardar, SectorBLL la vuelve a calcular con los conteos
            circulacion = esEdicion ? sectorBLL.ObtenerSectorPorCodigo(int.Parse(hfCodigoSector.Value))?.Circulacion : null;
        }
        string ubicacion = ddlUbicacionSector.SelectedValue;
        if (TienePlanoVigente())
        {
            // Se conservan los valores guardados: si el sector está dibujado, el plano los vuelve a calcular
            SectorBE actual = esEdicion ? sectorBLL.ObtenerSectorPorCodigo(int.Parse(hfCodigoSector.Value)) : null;
            superficie = actual?.Superficie;
            ubicacion = actual?.Ubicacion ?? "";
        }
        SectorBE sector = new SectorBE(esEdicion ? int.Parse(hfCodigoSector.Value) : 0, CodigoLocalActual, tbNombreSector.Text.Trim(), ddlTipoSector.SelectedValue, ubicacion, circulacion, tbDescripcionSector.Text.Trim(), true, superficie);
        if (esEdicion) { sectorBLL.ModificarSector(sector); }
        else { sectorBLL.CrearSector(sector); }
        pnlModalSector.Style["display"] = "none";
        string mensaje = Traducir(esEdicion ? "layout.msgSectorModificado" : "layout.msgSectorCreado");
        if (!esEdicion && TienePlanoVigente()) mensaje += " " + Traducir("plano.msgSectorParaDibujar");
        MostrarMensaje(mensaje, esExito: true);
        CargarSectores();
    }
    protected void rptLayouts_ItemCommand(object source, RepeaterCommandEventArgs e)
    {
        int codigoLayout = int.Parse(e.CommandArgument.ToString());
        switch (e.CommandName)
        {
            case "VerDetalle":
                MostrarDetalleLayout(codigoLayout);
                CargarLayouts();
                break;
            case "EditarPlano":
                LayoutBE layout = layoutBLL.ObtenerLayoutPorCodigo(codigoLayout);
                // Un layout viejo (imagen) todavía no tiene plano: se arranca con la propuesta armada con los sectores
                PlanoLocal plano = planoBLL.ObtenerPlano(codigoLayout) ?? planoBLL.CrearPlanoSugerido(CodigoLocalActual);
                AbrirEditor(layout, plano);
                CargarLayouts();
                break;
            case "MarcarVigente":
                layoutBLL.MarcarVigente(codigoLayout);
                MostrarMensaje(Traducir("layout.msgVigente"), esExito: true);
                CerrarEditor();
                CargarLayouts();
                CargarSectores();
                break;
            case "EliminarLayout":
                layoutBLL.EliminarLayout(codigoLayout);
                MostrarMensaje(Traducir("layout.msgEliminado"), esExito: true);
                CerrarEditor();
                CargarLayouts();
                CargarSectores();
                break;
        }
    }
    protected void rptSectores_ItemCommand(object source, RepeaterCommandEventArgs e)
    {
        if (e.CommandName == "EditarSector")
        {
            int codigoSector = int.Parse(e.CommandArgument.ToString());
            SectorBE sector = sectorBLL.ObtenerSectorPorCodigo(codigoSector);
            hfEsEdicionSector.Value = "true";
            hfCodigoSector.Value = sector.CodigoSector.ToString();
            litTituloModalSector.Text = Traducir("layout.modalSectorEditar");
            btnGuardarSector.Text = Traducir("comun.guardarCambios");
            tbNombreSector.Text = sector.Nombre;
            if (ddlTipoSector.Items.FindByValue(sector.Tipo ?? "") != null) ddlTipoSector.SelectedValue = sector.Tipo;
            if (ddlUbicacionSector.Items.FindByValue(sector.Ubicacion ?? "") != null) ddlUbicacionSector.SelectedValue = sector.Ubicacion;
            tbCirculacionSector.Text = MostrarDecimal(sector.Circulacion);
            tbSuperficieSector.Text = MostrarDecimal(sector.Superficie);
            tbDescripcionSector.Text = sector.Descripcion;
            ConfigurarCamposDelPlano();
            pnlModalSector.Style["display"] = "flex";
        }
    }
}
