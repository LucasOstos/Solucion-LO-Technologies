using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using SERVICIO.Logica;

/// <summary>
/// Página base de las pantallas que requieren sesión iniciada.
/// Patrón Template Method — rol: CLASE ABSTRACTA. OnInit es el método plantilla: fija los pasos del control de acceso
/// (sesión iniciada → integridad de la base → permiso de la pantalla) y deja que cada página complete los pasos
/// variables sobrescribiendo PermisoRequerido y PermitidaConIntegridadComprometida (las clases concretas son
/// PaginaUsuarios, PaginaStockVentas, etc.).
/// </summary>
public class PaginaSegura : PaginaBase
{
    #region Template Method — Pasos variables (los define cada página)
    protected virtual bool PermitidaConIntegridadComprometida
    {
        get { return false; }
    }
    protected virtual string PermisoRequerido
    {
        get { return null; }
    }
    #endregion

    #region Template Method — Método plantilla (el orden de los pasos no cambia)
    protected override void OnInit(EventArgs e)
    {
        base.OnInit(e);
        if (!Sesion.Instancia.IsLogueado())
        {
            Response.Redirect("~/PaginaLogin.aspx", true);
            return;
        }
        if (Sesion.Instancia.IntegridadComprometida && !PermitidaConIntegridadComprometida)
        {
            Response.Redirect("~/PaginaDigitosVerificadores.aspx", true);
            return;
        }
        if (PermisoRequerido != null && !Sesion.Instancia.TienePermiso(PermisoRequerido))
        {
            Response.Redirect("~/PaginaPrincipal.aspx", true);
        }
    }
    #endregion
    protected override void OnPreRender(EventArgs e)
    {
        AplicarPermisosAControles(this);
        ClientScript.RegisterClientScriptInclude(typeof(PaginaSegura), "Mensajes", ResolveUrl("~/JS/Mensajes.js"));
        base.OnPreRender(e);
    }
    protected override void OnError(EventArgs e)
    {
        Exception error = Server.GetLastError();
        if (error != null && error.GetBaseException() is UnauthorizedAccessException)
        {
            Server.ClearError();
            Response.Redirect("~/PaginaPrincipal.aspx", false);
            Context.ApplicationInstance.CompleteRequest();
            return;
        }
        base.OnError(e);
    }
    private void AplicarPermisosAControles(Control pRaiz)
    {
        foreach (Control control in pRaiz.Controls)
        {
            if (control is WebControl webControl)
            {
                string permiso = webControl.Attributes["Permiso"];
                if (!string.IsNullOrEmpty(permiso))
                {
                    webControl.Visible = Sesion.Instancia.TienePermiso(permiso);
                    webControl.Attributes.Remove("Permiso");
                }
            }
            if (control.HasControls()) AplicarPermisosAControles(control);
        }
    }
}