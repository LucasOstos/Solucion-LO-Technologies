using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using BE;
using SERVICIO.Logica;

public partial class PaginaBackupRestore : PaginaSegura
{
    protected override string PermisoRequerido
    {
        get { return PermisoNombres.RealizarBackupRestore; }
    }
    protected override string ClaveTitulo
    {
        get { return "backup.titulo"; }
    }
    private string PalabraConfirmar
    {
        get { return Traducir("backup.palabraConfirmar"); }
    }
    private BackupRestore gestorBackup = new BackupRestore();
    protected void Page_Load(object sender, EventArgs e)
    {
        pnlModalRestaurar.Style["display"] = "none";
        if (!IsPostBack)
        {
            CargarBackups();
        }
    }

    #region Funciones
    private void CargarBackups()
    {
        List<Backup> backups = gestorBackup.ObtenerBackups();
        if (backups.Count == 0)
        {
            rptBackups.Visible = false;
            lblSinBackups.Visible = true;
        }
        else
        {
            rptBackups.Visible = true;
            lblSinBackups.Visible = false;
            rptBackups.DataSource = backups;
            rptBackups.DataBind();
            Backup ultimo = backups[0];
            litUltimoBackup.Text = ultimo.Fecha.ToString("dd/MM/yyyy HH:mm");
        }
    }
    private void AbrirModalRestaurar(string nombreArchivo)
    {
        Backup backup = gestorBackup.ObtenerBackupPorNombreArchivo(nombreArchivo);
        hfNombreArchivo.Value = backup.NombreArchivo;
        litFechaRestaurar.Text = backup.Fecha.ToString("dd/MM/yyyy HH:mm");
        litTamanioRestaurar.Text = backup.Tamanio;
        tbConfirmarRestauracion.Text = "";
        lblConfirmarRestauracion.Text = Traducir("backup.escribiConfirmar", PalabraConfirmar);
        tbConfirmarRestauracion.Attributes["placeholder"] = PalabraConfirmar;
        pnlModalRestaurar.Style["display"] = "flex";
    }
    private void MostrarMensajeModal(string texto)
    {
        lblMensajeModal.Text = texto;
        lblMensajeModal.Visible = true;
    }
    private void MostrarMensaje(string texto, bool esExito)
    {
        lblMensaje.Text = texto;
        lblMensaje.CssClass = esExito ? "mensaje" : "mensaje mensaje-error";
        lblMensaje.Visible = true;
    }
    #endregion

    protected void btnCrearBackup_Click(object sender, EventArgs e)
    {
        try
        {
            gestorBackup.RealizarBackup();
            MostrarMensaje(Traducir("backup.msgRealizado"), esExito: true);
        }
        catch (ExcepcionTraducible error)
        {
            // Mensaje según la causa (permisos, carpeta...). El detalle técnico ya quedó en la bitácora.
            MostrarMensaje(TraducirError(error), esExito: false);
        }
        catch (Exception)
        {
            MostrarMensaje(Traducir("backup.errRealizar"), esExito: false);
        }
        CargarBackups();
    }

    protected void rptBackups_ItemCommand(object source, RepeaterCommandEventArgs e)
    {
        string nombreArchivo = e.CommandArgument.ToString();
        switch (e.CommandName)
        {
            case "Descargar":
                Backup backup = gestorBackup.ObtenerBackupPorNombreArchivo(nombreArchivo);
                Response.ContentType = "application/octet-stream";
                Response.AppendHeader("Content-Disposition", $"attachment; filename={backup.NombreArchivo}");
                Response.TransmitFile(backup.RutaArchivo);
                Response.End();
                break;
            case "Restaurar":
                AbrirModalRestaurar(nombreArchivo);
                break;
        }
    }
    protected void btnConfirmarRestaurar_Click(object sender, EventArgs e)
    {
        if (!string.Equals(tbConfirmarRestauracion.Text.Trim(), PalabraConfirmar, StringComparison.CurrentCultureIgnoreCase))
        {
            MostrarMensajeModal(Traducir("backup.errEscribirConfirmar", PalabraConfirmar));
            pnlModalRestaurar.Style["display"] = "flex";
            tbConfirmarRestauracion.Focus();
            return;
        }
        try
        {
            gestorBackup.RealizarRestore(hfNombreArchivo.Value);
            pnlModalRestaurar.Style["display"] = "none";
            GestorIdioma.Instancia.RecargarIdiomas();
            MostrarMensaje(Traducir("backup.msgRestaurada"), esExito: true);
        }
        catch (ExcepcionTraducible error)
        {
            // Mensaje según la causa (permisos, archivo inválido...). El detalle técnico ya quedó en la bitácora.
            pnlModalRestaurar.Style["display"] = "none";
            MostrarMensaje(TraducirError(error), esExito: false);
        }
        catch (Exception)
        {
            pnlModalRestaurar.Style["display"] = "none";
            MostrarMensaje(Traducir("comun.errRestaurar"), esExito: false);
        }
        CargarBackups();
    }
}