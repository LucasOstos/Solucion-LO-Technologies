<%@ Page Language="C#" AutoEventWireup="true" CodeFile="PaginaIntegracion.aspx.cs" Inherits="PaginaIntegracion" %>
<%@ Register TagPrefix="uc" TagName="BotonVolverMenu" Src="~/Controles/BotonVolverMenu.ascx" %>
<%@ Register TagPrefix="uc" TagName="PanelAyuda" Src="~/Controles/PanelAyuda.ascx" %>

<!DOCTYPE html>

<html xmlns="http://www.w3.org/1999/xhtml">
<head runat="server">
    <meta http-equiv="Content-Type" content="text/html; charset=utf-8" />
    <title>Integración - LO Technologies</title>
    <link rel="stylesheet" type="text/css" href="/Estilos/BotonVolverMenu.css" />
    <link rel="stylesheet" type="text/css" href="/Estilos/Comun.css" />
    <link rel="stylesheet" type="text/css" href="/Estilos/EstilosIntegracion.css" />
    <script type="text/javascript" src="/JS/IntegracionJS.js"></script>
</head>
<body>
    <form id="formIntegracion" runat="server">
        <%-- Envíos y modo "en vivo" sin recargar toda la página --%>
        <asp:ScriptManager ID="scriptManager" runat="server" />
        <div class="pagina">
            <div class="contenedor">

                <uc:BotonVolverMenu ID="volverMenu" runat="server" />

                <div class="encabezado">
                    <div>
                        <h1 runat="server" clave="principal.integracion.titulo">Integración</h1>
                        <p class="subtitulo" runat="server" clave="integracion.subtitulo">Datos que llegan del sistema de punto de venta del local</p>
                    </div>
                    <div class="acciones-encabezado">
                        <uc:PanelAyuda ID="ayuda" runat="server" Pantalla="integracion" />
                    </div>
                </div>

                <asp:Label ID="lblMensaje" runat="server" CssClass="mensaje" Visible="false" EnableViewState="false" role="status" />

                <div class="filtros">
                    <asp:DropDownList ID="ddlLocal" runat="server" CssClass="selector" ClaveAria="comun.local" AutoPostBack="true" OnSelectedIndexChanged="ddlLocal_SelectedIndexChanged" />
                </div>

                <%-- 1. Conexión: dirección del web service y clave de la empresa --%>
                <div class="tarjeta int-tarjeta" id="pnlConexion">
                    <h2 runat="server" clave="integracion.conexion">Conexión</h2>
                    <p class="texto-secundario" runat="server" clave="integracion.conexionAyuda">Esto es lo que se configura en el sistema de punto de venta del cliente: la dirección del web service y la clave de la empresa.</p>
                    <div class="fila-formulario">
                        <div class="grupo-campo">
                            <asp:Label runat="server" Text="Dirección del web service" AssociatedControlID="tbDireccion" Clave="integracion.direccion" />
                            <asp:TextBox ID="tbDireccion" runat="server" CssClass="modal-campo int-mono" ReadOnly="true" ClientIDMode="Static" />
                            <span class="campo-ayuda"><asp:HyperLink ID="lnkWsdl" runat="server" Target="_blank" Text="Ver la descripción del servicio (WSDL)" Clave="integracion.verWsdl" /></span>
                        </div>
                    </div>
                    <div class="int-clave-estado">
                        <div>
                            <span class="int-etiqueta" runat="server" clave="integracion.claveEmpresa">Clave de integración de la empresa</span>
                            <asp:Label ID="lblEstadoClave" runat="server" CssClass="etiqueta" />
                        </div>
                        <%-- El texto (Generar / Regenerar) y la confirmación se ponen desde el código según haya clave o no --%>
                        <asp:Button ID="btnGenerarClave" runat="server" CssClass="int-boton boton-secundario" Text="Generar clave"
                            OnClick="btnGenerarClave_Click" CausesValidation="false" />
                    </div>
                    <asp:Panel ID="pnlClaveNueva" runat="server" CssClass="int-clave-nueva" Visible="false">
                        <p runat="server" clave="integracion.claveNuevaAviso">Copiá la clave ahora: por seguridad se guarda cifrada y no se vuelve a mostrar.</p>
                        <div class="int-copiar">
                            <asp:TextBox ID="tbClaveNueva" runat="server" CssClass="modal-campo int-mono" ReadOnly="true" ClientIDMode="Static" ClaveAria="integracion.claveEmpresa" />
                            <button type="button" id="btnCopiarClave" class="int-boton boton-secundario" onclick="copiarClave('tbClaveNueva', this)" runat="server" clientidmode="Static" clave="integracion.copiar">Copiar</button>
                        </div>
                    </asp:Panel>
                </div>

                <asp:UpdatePanel ID="upSimulador" runat="server">
                    <ContentTemplate>
                        <%-- 2. Sistema de punto de venta simulado --%>
                        <div class="tarjeta int-tarjeta" id="pnlSimulador">
                            <h2 runat="server" clave="integracion.simulador">Sistema de punto de venta simulado</h2>
                            <p class="texto-secundario" runat="server" clave="integracion.simuladorAyuda">Genera tickets, stock y conteos de personas como lo haría el sistema del local y los envía de verdad al web service, con la clave de la empresa.</p>
                            <asp:Label ID="lblMensajeSimulador" runat="server" CssClass="mensaje mensaje-error" Visible="false" EnableViewState="false" role="alert" />

                            <div class="fila-formulario">
                                <div class="grupo-campo">
                                    <asp:Label runat="server" Text="Clave de integración *" AssociatedControlID="tbClaveSimulador" Clave="integracion.claveSimulador" />
                                    <asp:TextBox ID="tbClaveSimulador" runat="server" CssClass="modal-campo int-mono" ClientIDMode="Static" autocomplete="off" spellcheck="false" />
                                </div>
                                <div class="grupo-campo">
                                    <asp:Label runat="server" Text="Tickets por día" AssociatedControlID="tbTickets" Clave="integracion.ticketsDia" />
                                    <asp:TextBox ID="tbTickets" runat="server" CssClass="modal-campo" TextMode="Number" min="1" max="2000" Text="150" />
                                </div>
                            </div>
                            <div class="fila-formulario">
                                <div class="grupo-campo">
                                    <asp:Label runat="server" Text="Desde" AssociatedControlID="tbDesde" Clave="integracion.desde" />
                                    <asp:TextBox ID="tbDesde" runat="server" CssClass="modal-campo" TextMode="Date" />
                                </div>
                                <div class="grupo-campo">
                                    <asp:Label runat="server" Text="Hasta" AssociatedControlID="tbHasta" Clave="integracion.hasta" />
                                    <asp:TextBox ID="tbHasta" runat="server" CssClass="modal-campo" TextMode="Date" />
                                </div>
                            </div>
                            <fieldset class="int-que-enviar">
                                <legend runat="server" clave="integracion.queEnviar">Qué enviar</legend>
                                <asp:CheckBox ID="chkVentas" runat="server" Checked="true" Text="Ventas (tickets)" Clave="integracion.enviarVentas" />
                                <asp:CheckBox ID="chkStock" runat="server" Checked="true" Text="Stock al cierre" Clave="integracion.enviarStock" />
                                <asp:CheckBox ID="chkConteos" runat="server" Checked="true" Text="Conteos de personas" Clave="integracion.enviarConteos" />
                            </fieldset>
                            <div class="int-botones">
                                <asp:Button ID="btnEnviar" runat="server" CssClass="int-boton boton-primario" Text="Enviar período" Clave="integracion.btnEnviar" OnClick="btnEnviar_Click" CausesValidation="false" />
                                <asp:Button ID="btnIniciarVivo" runat="server" CssClass="int-boton boton-secundario" Text="Iniciar en vivo" Clave="integracion.btnIniciarVivo" OnClick="btnIniciarVivo_Click" CausesValidation="false" />
                                <asp:Button ID="btnDetenerVivo" runat="server" CssClass="int-boton boton-peligro" Text="Detener" Clave="integracion.btnDetenerVivo" OnClick="btnDetenerVivo_Click" CausesValidation="false" Visible="false" />
                                <%-- IntegracionJS.js lo muestra mientras se espera la respuesta --%>
                                <span id="spanEnviando" runat="server" clientidmode="Static" class="int-enviando" clave="integracion.enviando" hidden="hidden">Enviando…</span>
                            </div>
                            <asp:Label ID="lblVivo" runat="server" CssClass="int-vivo" Visible="false" role="status" />
                            <%-- En vivo: cada 10 segundos se genera y se envía un tramo de 10 minutos que termina en ese momento --%>
                            <asp:Timer ID="tmrVivo" runat="server" Interval="10000" Enabled="false" OnTick="tmrVivo_Tick" />

                            <asp:Panel ID="pnlResultados" runat="server" Visible="false" CssClass="int-resultados">
                                <h3 runat="server" clave="integracion.ultimoEnvio">Último envío</h3>
                                <asp:Literal ID="litResultados" runat="server" />
                            </asp:Panel>
                        </div>

                        <%-- 3. Lotes recibidos --%>
                        <div class="tarjeta int-tarjeta" id="pnlLotes">
                            <h2 runat="server" clave="integracion.lotes">Lotes recibidos</h2>
                            <p class="texto-secundario" runat="server" clave="integracion.lotesAyuda">Todo lo que entró al local: por la integración o por archivo. "Deshacer" borra las ventas o los conteos de ese lote.</p>
                            <asp:Label ID="lblMensajeLotes" runat="server" CssClass="mensaje" Visible="false" EnableViewState="false" role="status" />
                            <table class="tabla">
                                <thead>
                                    <tr>
                                        <th runat="server" clave="stock.colFecha">Fecha</th>
                                        <th runat="server" clave="integracion.colOrigen">Origen</th>
                                        <th runat="server" clave="stock.tipoDato">Tipo de dato</th>
                                        <th runat="server" clave="integracion.colAceptados">Aceptados</th>
                                        <th runat="server" clave="integracion.colRechazados">Rechazados</th>
                                        <th runat="server" clave="comun.estado">Estado</th>
                                        <th runat="server" clave="stock.colAccion">Acción</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    <asp:Repeater ID="rptLotes" runat="server" OnItemCommand="rptLotes_ItemCommand">
                                        <ItemTemplate>
                                            <tr>
                                                <td><%# Eval("Fecha", "{0:dd/MM/yyyy HH:mm:ss}") %></td>
                                                <td class="texto-principal"><%# "#" + Eval("CodigoImportacion") + " " + HttpUtility.HtmlEncode(TraducirValor(Eval("Origen"))) %></td>
                                                <td><%# TraducirValor(Eval("Tipo")) %></td>
                                                <td><%# Eval("CantidadFilas") %></td>
                                                <td><%# MostrarRechazados(Container.DataItem) %></td>
                                                <td><span class='<%# "etiqueta " + ((string)Eval("Estado") == "Aplicada" ? "etiqueta-activo" : "etiqueta-inactivo") %>'><%# TraducirValor(Eval("Estado")) %></span></td>
                                                <td>
                                                    <asp:LinkButton runat="server" CssClass="boton-icono" CommandName="Deshacer" CommandArgument='<%# Eval("CodigoImportacion") %>'
                                                        Visible='<%# (bool)Eval("PuedeDeshacer") %>' Text="Deshacer" Clave="importar.deshacer"
                                                        ClaveConfirmar="integracion.confirmarDeshacer" CausesValidation="false" />
                                                </td>
                                            </tr>
                                        </ItemTemplate>
                                    </asp:Repeater>
                                </tbody>
                            </table>
                            <asp:Label ID="lblSinLotes" runat="server" Text="Todavía no llegaron datos a este local." Clave="integracion.sinLotes" Visible="false" CssClass="sin-resultados" />
                        </div>
                    </ContentTemplate>
                </asp:UpdatePanel>

            </div>
        </div>
    </form>
</body>
</html>
