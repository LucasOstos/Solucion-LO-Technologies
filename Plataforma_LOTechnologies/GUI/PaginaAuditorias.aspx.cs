using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using BE;
using ClosedXML.Excel;
using SERVICIO.Logica;

public partial class PaginaAuditorias : PaginaSegura
{
    protected override string PermisoRequerido
    {
        get { return PermisoNombres.ConsultarBitacora; }
    }
    protected override string ClaveTitulo
    {
        get { return "auditoria.titulo"; }
    }
    protected void Page_Load(object sender, EventArgs e)
    {
        if (!IsPostBack)
        {
            CargarDropdownTipos();
            CargarBitacora(ObtenerSucesosActuales());
            lblMostrando.Text = Traducir("auditoria.ultimosTresDias");
        }
    }

    #region Funciones
    private void CargarDropdownTipos()
    {
        List<string> tipos = SucesoServicio.Instancia.ObtenerTiposSuceso();
        ddlTipoSuceso.Items.Clear();
        ddlTipoSuceso.Items.Add(new System.Web.UI.WebControls.ListItem(Traducir("auditoria.todasAcciones"), ""));
        foreach (string tipo in tipos)
        {
            ddlTipoSuceso.Items.Add(new System.Web.UI.WebControls.ListItem(tipo, tipo));
        }
    }
    // Paginado: se muestran 15 sucesos por página; el filtro aplicado se guarda en el ViewState para
    // volver a consultar al pasar de página
    private const int SUCESOS_POR_PAGINA = 15;
    private int PaginaActual
    {
        get { return (int?)ViewState["Pagina"] ?? 0; }
        set { ViewState["Pagina"] = value; }
    }
    private List<Suceso> ObtenerSucesosActuales()
    {
        if (!((bool?)ViewState["HayFiltro"] ?? false)) return SucesoServicio.Instancia.ObtenerSucesosUltimosTresDias();
        return SucesoServicio.Instancia.FiltrarSucesos((DateTime?)ViewState["FiltroDesde"], (DateTime?)ViewState["FiltroHasta"],
            (string)ViewState["FiltroBusqueda"], (string)ViewState["FiltroTipo"], (int?)ViewState["FiltroCriticidad"]);
    }
    private void CargarBitacora(List<Suceso> sucesos)
    {
        int paginas = Math.Max(1, (int)Math.Ceiling(sucesos.Count / (double)SUCESOS_POR_PAGINA));
        PaginaActual = Math.Max(0, Math.Min(PaginaActual, paginas - 1));
        if (sucesos.Count == 0)
        {
            rptBitacora.Visible = false;
            lblSinSucesos.Visible = true;
        }
        else
        {
            rptBitacora.Visible = true;
            lblSinSucesos.Visible = false;
            rptBitacora.DataSource = sucesos.Skip(PaginaActual * SUCESOS_POR_PAGINA).Take(SUCESOS_POR_PAGINA).ToList();
            rptBitacora.DataBind();
        }
        pnlPaginas.Visible = paginas > 1;
        lblPagina.Text = Traducir("auditoria.paginaDe", PaginaActual + 1, paginas);
        btnAnterior.Enabled = PaginaActual > 0;
        btnSiguiente.Enabled = PaginaActual < paginas - 1;
    }
    public string ObtenerClaseCriticidad(string criticidad)
    {
        switch (criticidad)
        {
            case "1": return "etiqueta-activo";
            case "2": return "aud-etiqueta-warn";
            case "3": return "etiqueta-inactivo";
            default: return "";
        }
    }
    private void MostrarMensaje(string texto, bool esExito)
    {
        lblMensaje.Text = texto;
        lblMensaje.CssClass = esExito ? "mensaje" : "mensaje mensaje-error";
        lblMensaje.Visible = true;
    }
    #endregion

    protected void btnFiltrar_Click(object sender, EventArgs e)
    {
        string busqueda = tbBuscar.Text.Trim();
        DateTime? desde = null, hasta = null;
        DateTime fechaDesdeParsed, fechaHastaParsed;
        bool tieneDesde = DateTime.TryParse(tbFechaDesde.Text, out fechaDesdeParsed);
        bool tieneHasta = DateTime.TryParse(tbFechaHasta.Text, out fechaHastaParsed);
        if (tieneDesde) desde = fechaDesdeParsed;
        if (tieneHasta) hasta = fechaHastaParsed;
        string tipoSuceso = ddlTipoSuceso.SelectedValue;
        int? criticidad = string.IsNullOrEmpty(ddlCriticidad.SelectedValue) ? (int?)null : int.Parse(ddlCriticidad.SelectedValue);
        bool hayAlgunFiltro = !string.IsNullOrEmpty(busqueda) || desde.HasValue || hasta.HasValue || !string.IsNullOrEmpty(tipoSuceso) || criticidad.HasValue;
        if (!hayAlgunFiltro)
        {
            MostrarMensaje(Traducir("auditoria.errSinFiltro"), esExito: false);
            return;
        }
        if (desde.HasValue && hasta.HasValue && desde.Value > hasta.Value)
        {
            MostrarMensaje(Traducir("auditoria.errFechas"), esExito: false);
            return;
        }
        ViewState["HayFiltro"] = true;
        ViewState["FiltroDesde"] = desde;
        ViewState["FiltroHasta"] = hasta;
        ViewState["FiltroBusqueda"] = busqueda;
        ViewState["FiltroTipo"] = tipoSuceso;
        ViewState["FiltroCriticidad"] = criticidad;
        PaginaActual = 0;
        List<Suceso> resultado = ObtenerSucesosActuales();
        if (resultado.Count == 0)
        {
            MostrarMensaje(Traducir("auditoria.msgSinSucesos"), esExito: true);
        }
        else
        {
            lblMensaje.Visible = false;
        }
        lblMostrando.Text = Traducir("auditoria.mostrandoFiltrados", resultado.Count);
        CargarBitacora(resultado);
    }

    protected void btnExportarLog_Click(object sender, EventArgs e)
    {
        List<Suceso> sucesos = SucesoServicio.Instancia.ObtenerSucesos();
        using (var workbook = new XLWorkbook())
        {
            var hoja = workbook.Worksheets.Add(Traducir("auditoria.hoja"));
            // Encabezados
            hoja.Cell(1, 1).Value = Traducir("auditoria.colFecha");
            hoja.Cell(1, 2).Value = Traducir("usuarios.colUsuario");
            hoja.Cell(1, 3).Value = Traducir("auditoria.colTipo");
            hoja.Cell(1, 4).Value = Traducir("auditoria.colDetalle");
            hoja.Cell(1, 5).Value = Traducir("auditoria.colNivel");
            hoja.Range(1, 1, 1, 5).Style.Font.Bold = true;
            // Filas
            int fila = 2;
            foreach (var s in sucesos)
            {
                hoja.Cell(fila, 1).Value = s.Fecha;
                hoja.Cell(fila, 1).Style.DateFormat.Format = "dd/MM/yyyy HH:mm:ss";
                hoja.Cell(fila, 2).Value = s.Usuario;
                hoja.Cell(fila, 3).Value = s.TipoSuceso;
                hoja.Cell(fila, 4).Value = s.Descripcion;
                hoja.Cell(fila, 5).Value = s.Criticidad;
                fila++;
            }
            hoja.Columns().AdjustToContents();
            using (var stream = new System.IO.MemoryStream())
            {
                workbook.SaveAs(stream);
                Response.Clear();
                Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                Response.AppendHeader("Content-Disposition", $"attachment; filename=auditoria_{DateTime.Now:yyyyMMddHHmmss}.xlsx");
                Response.BinaryWrite(stream.ToArray());
                Response.End();
            }
        }
    }
    protected void btnAnterior_Click(object sender, EventArgs e)
    {
        PaginaActual--;
        CargarBitacora(ObtenerSucesosActuales());
    }
    protected void btnSiguiente_Click(object sender, EventArgs e)
    {
        PaginaActual++;
        CargarBitacora(ObtenerSucesosActuales());
    }
}