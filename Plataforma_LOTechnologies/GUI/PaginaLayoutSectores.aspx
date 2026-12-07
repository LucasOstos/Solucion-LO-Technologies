<%@ Page Language="C#" AutoEventWireup="true" CodeFile="PaginaLayoutSectores.aspx.cs" Inherits="PaginaLayoutSectores" %>
<%@ Register TagPrefix="uc" TagName="BotonVolverMenu" Src="~/Controles/BotonVolverMenu.ascx" %>
<%@ Register TagPrefix="uc" TagName="PanelAyuda" Src="~/Controles/PanelAyuda.ascx" %>

<!DOCTYPE html>

<html xmlns="http://www.w3.org/1999/xhtml">
<head runat="server">
    <meta http-equiv="Content-Type" content="text/html; charset=utf-8" />
    <title>Layout y Sectores - LO Technologies</title>
    <link rel="stylesheet" type="text/css" href="/Estilos/BotonVolverMenu.css" />
    <link rel="stylesheet" type="text/css" href="/Estilos/Comun.css" />
    <link rel="stylesheet" type="text/css" href="/Estilos/EstilosLayoutSectores.css" />
    <link rel="stylesheet" type="text/css" href="/Estilos/PlanoEditor.css" />
    <link rel="stylesheet" type="text/css" href="/Estilos/MapaLocal.css" />
    <script type="text/javascript" src="/JS/LayoutSectoresJS.js"></script>
    <script type="text/javascript" src="/JS/PlanoEditorJS.js"></script>
</head>
<body>
    <form id="formLayoutSectores" runat="server">
        <div class="pagina">
            <div class="contenedor">
                <uc:BotonVolverMenu ID="volverMenu" runat="server" />
                <div class="encabezado">
                    <div>
                        <h1 runat="server" Clave="principal.layout.titulo">Layout y Sectores</h1>
                    </div>
                    <div class="acciones-encabezado">
                        <uc:PanelAyuda ID="ayuda" runat="server" Pantalla="layout" />
                        <asp:DropDownList ID="ddlLocal" runat="server" CssClass="selector" ClaveAria="comun.local" AutoPostBack="true" OnSelectedIndexChanged="ddlLocal_SelectedIndexChanged" />
                    </div>
                </div>
                <asp:Label ID="lblMensaje" runat="server" CssClass="mensaje" Visible="false" EnableViewState="false" />
                <asp:HiddenField ID="hfPestania" runat="server" ClientIDMode="Static" />
                <div class="pestanias">
                    <span id="tabLayout" runat="server" ClientIDMode="Static" class="pestania pestania-activa" onclick="mostrarPestania('layout')" Clave="layout.tabLayout">Layout del Local</span>
                    <span id="tabSectores" runat="server" ClientIDMode="Static" class="pestania" onclick="mostrarPestania('sectores')" Clave="layout.tabSectores">Gestión de Sectores</span>
                </div>
                <div id="panelLayout" class="panel-pestania">
                    <div class="acciones-tab">
                        <asp:Button ID="btnCargarLayout" runat="server" CssClass="boton-nuevo"
                            Text="Nuevo layout" Clave="layout.btnNuevo" OnClick="btnCargarLayout_Click" CausesValidation="false" />
                    </div>

                    <%-- Editor del plano: se abre con "Nuevo layout" o "Editar plano" --%>
                    <asp:Panel ID="pnlEditorPlano" runat="server" CssClass="tarjeta" Visible="false" data-ayuda-tema="layout.cargar">
                        <h2><asp:Literal ID="litTituloEditor" runat="server" /></h2>
                        <asp:Label ID="lblErroresPlano" runat="server" CssClass="mensaje mensaje-error" Visible="false" EnableViewState="false" />
                        <asp:HiddenField ID="hfCodigoLayoutEditor" runat="server" />
                        <asp:HiddenField ID="hfPlano" runat="server" ClientIDMode="Static" />
                        <div class="fila-formulario">
                            <div class="grupo-campo">
                                <asp:Label runat="server" Text="Nombre del layout *" AssociatedControlID="tbNombreLayout" Clave="layout.nombre" />
                                <asp:TextBox ID="tbNombreLayout" runat="server" CssClass="modal-campo" MaxLength="50" placeholder="Ej: Layout Principal 2026" ClavePlaceholder="layout.ejNombre" />
                                <asp:RequiredFieldValidator runat="server" ControlToValidate="tbNombreLayout" CssClass="campo-error"
                                    ErrorMessage="Ingrese el nombre del layout" Clave="layout.errNombre" Display="Dynamic" ValidationGroup="vgPlano" />
                            </div>
                            <div class="grupo-campo">
                                <asp:Label runat="server" Text="Fecha *" AssociatedControlID="tbFechaLayout" Clave="comun.fechaObligatoria" />
                                <asp:TextBox ID="tbFechaLayout" runat="server" CssClass="modal-campo" TextMode="Date" />
                                <asp:RequiredFieldValidator runat="server" ControlToValidate="tbFechaLayout" CssClass="campo-error"
                                    ErrorMessage="Ingrese la fecha" Clave="comun.errFecha" Display="Dynamic" ValidationGroup="vgPlano" />
                            </div>
                            <div class="grupo-campo">
                                <asp:Label runat="server" Text="Estado *" AssociatedControlID="ddlEstadoLayout" Clave="comun.estadoObligatorio" />
                                <asp:DropDownList ID="ddlEstadoLayout" runat="server" CssClass="modal-campo">
                                    <asp:ListItem Text="Activo" Value="Activo" Clave="comun.activo" />
                                    <asp:ListItem Text="Inactivo" Value="Inactivo" Clave="comun.inactivo" />
                                    <asp:ListItem Text="Borrador" Value="Borrador" Clave="valor.borrador" />
                                </asp:DropDownList>
                                <span class="texto-secundario" runat="server" Clave="layout.ayudaVigente">Activo = plano vigente del local: reemplaza al anterior y es el que usan los escenarios y el mapa.</span>
                            </div>
                        </div>
                        <div class="grupo-campo">
                            <asp:Label runat="server" Text="Descripción *" AssociatedControlID="tbDescripcionLayout" Clave="comun.descripcionObligatoria" />
                            <asp:TextBox ID="tbDescripcionLayout" runat="server" CssClass="modal-campo" TextMode="MultiLine" Rows="2"
                                placeholder="Descripción básica de la distribución del local..." ClavePlaceholder="layout.ejDescripcion" />
                            <asp:RequiredFieldValidator runat="server" ControlToValidate="tbDescripcionLayout" CssClass="campo-error"
                                ErrorMessage="Ingrese la descripción" Clave="comun.errDescripcion" Display="Dynamic" ValidationGroup="vgPlano" />
                        </div>
                        <div class="plano-tamanio">
                            <div class="grupo-campo">
                                <label for="tbColumnas" runat="server" Clave="plano.columnas">Columnas (6 a 20)</label>
                                <input type="number" id="tbColumnas" class="modal-campo" min="6" max="20" step="1" />
                            </div>
                            <div class="grupo-campo">
                                <label for="tbFilas" runat="server" Clave="plano.filas">Filas (4 a 14)</label>
                                <input type="number" id="tbFilas" class="modal-campo" min="4" max="14" step="1" />
                            </div>
                            <div class="grupo-campo">
                                <label for="tbMetrosCelda" runat="server" Clave="plano.metrosCelda">m² por celda</label>
                                <input type="number" id="tbMetrosCelda" class="modal-campo" min="0.25" max="100" step="0.25" />
                            </div>
                        </div>
                        <p class="texto-secundario" runat="server" Clave="plano.instrucciones">Elegí una herramienta y hacé clic en las celdas o arrastrá para pintar. Con el teclado: flechas para moverte y Espacio para pintar. Abajo está el frente del local.</p>
                        <div id="planoEditor" runat="server" ClientIDMode="Static" class="plano-editor">
                            <div>
                                <p class="plano-paleta-titulo" runat="server" Clave="plano.herramientas">Herramientas</p>
                                <div id="planoPaleta" class="plano-paleta" role="radiogroup" runat="server" ClientIDMode="Static" ClaveAria="plano.herramientas"></div>
                            </div>
                            <div>
                                <div class="plano-orientacion">&#8593; <span runat="server" Clave="mapa.fondo">Fondo</span></div>
                                <div id="planoGrilla" class="plano-grilla" role="grid" runat="server" ClientIDMode="Static" ClaveAria="plano.grilla"></div>
                                <div class="plano-orientacion">&#8595; <span runat="server" Clave="mapa.frente">Frente (entrada)</span></div>
                            </div>
                            <div>
                                <p class="plano-paleta-titulo" runat="server" Clave="plano.resumen">Resumen</p>
                                <div id="planoResumen"></div>
                                <div id="planoAvisos" aria-live="polite"></div>
                            </div>
                        </div>
                        <div class="modal-botones">
                            <asp:Button ID="btnCancelarPlano" runat="server" CssClass="modal-boton-cancelar"
                                Text="Cancelar" Clave="comun.cancelar" OnClick="btnCancelarPlano_Click" CausesValidation="false" />
                            <asp:Button ID="btnGuardarPlano" runat="server" CssClass="modal-boton-guardar"
                                Text="Guardar layout" Clave="plano.btnGuardar" OnClick="btnGuardarPlano_Click" ValidationGroup="vgPlano" />
                        </div>
                    </asp:Panel>
                    <asp:Repeater ID="rptLayouts" runat="server" OnItemCommand="rptLayouts_ItemCommand">
                        <ItemTemplate>
                            <div class="ls-item">
                                <span class="avatar avatar-cuadrado">&#128196;</span>
                                <div class="ls-item-info">
                                    <div class="texto-principal">
                                        <%# Eval("Nombre") %>
                                        <span class='<%# "etiqueta " + ObtenerClaseEstadoLayout(Eval("Estado").ToString()) %>'><%# TraducirValor(Eval("Estado")) %></span>
                                        <asp:Label runat="server" CssClass="etiqueta etiqueta-info" Visible='<%# Eval("Estado").ToString() == "Activo" %>'
                                            Text="Plano vigente" Clave="layout.vigente" />
                                    </div>
                                    <div class="texto-secundario"><%# Eval("Descripcion") %></div>
                                    <div class="texto-secundario"><%# Eval("Fecha", "{0:yyyy-MM-dd}") %> &middot; <%# DescribirLayout(Container.DataItem) %></div>
                                </div>
                                <div class="ls-item-acciones">
                                    <asp:LinkButton runat="server" CssClass="boton-icono" ToolTip="Ver detalle" ClaveTitle="layout.verDetalle"
                                        CommandName="VerDetalle" CommandArgument='<%# Eval("CodigoLayout") %>' Text="Ver detalle" Clave="layout.verDetalle" />
                                    <asp:LinkButton runat="server" CssClass="boton-icono" ToolTip="Editar plano" ClaveTitle="plano.editar"
                                        CommandName="EditarPlano" CommandArgument='<%# Eval("CodigoLayout") %>' Text="Editar plano" Clave="plano.editar" CausesValidation="false" />
                                    <asp:LinkButton runat="server" CssClass="boton-icono" ToolTip="Marcar como vigente" ClaveTitle="layout.marcarVigente"
                                        Visible='<%# Eval("Estado").ToString() != "Activo" %>' CommandName="MarcarVigente" CommandArgument='<%# Eval("CodigoLayout") %>'
                                        Text="Marcar como vigente" Clave="layout.marcarVigente" />
                                    <asp:LinkButton runat="server" CssClass="boton-icono" ToolTip="Eliminar" ClaveTitle="comun.eliminar"
                                        CommandName="EliminarLayout" CommandArgument='<%# Eval("CodigoLayout") %>'
                                        ClaveConfirmar="layout.confirmarEliminar">&#128465;</asp:LinkButton>
                                </div>
                            </div>
                        </ItemTemplate>
                    </asp:Repeater>
                    <asp:Label ID="lblSinLayouts" runat="server" Text="Este local todavía no tiene layouts cargados." Clave="layout.sinLayouts" Visible="false" CssClass="sin-resultados" />
                </div>
                <div id="panelSectores" class="panel-pestania" style="display: none;">
                    <div class="acciones-tab">
                        <asp:Button ID="btnNuevoSector" runat="server" CssClass="boton-nuevo"
                            Text="Nuevo Sector" Clave="layout.btnNuevoSector" OnClick="btnNuevoSector_Click" CausesValidation="false" />
                    </div>
                    <asp:Panel ID="pnlMapaSectores" runat="server" CssClass="tarjeta" Visible="false">
                        <h2 runat="server" Clave="mapa.tituloCirculacion">Mapa del local: circulación estimada</h2>
                        <p class="texto-secundario" runat="server" Clave="plano.ayudaMapa">Plano vigente del local. El color de cada sector indica su circulación estimada.</p>
                        <asp:Literal ID="litMapaSectores" runat="server" />
                    </asp:Panel>
                    <div class="tarjeta">
                        <table class="tabla">
                            <thead>
                                <tr>
                                    <th runat="server" Clave="layout.colSector">Sector</th>
                                    <th runat="server" Clave="layout.colUbicacion">Ubicación</th>
                                    <th runat="server" Clave="layout.colCirculacion">Circulación</th>
                                    <th runat="server" Clave="layout.colSuperficie">Superficie</th>
                                    <th runat="server" Clave="layout.colProductos">N° Productos</th>
                                    <th runat="server" Clave="comun.acciones">Acciones</th>
                                </tr>
                            </thead>
                            <tbody>
                                <asp:Repeater ID="rptSectores" runat="server" OnItemCommand="rptSectores_ItemCommand">
                                    <ItemTemplate>
                                        <tr>
                                            <td class="texto-principal"><%# Eval("Nombre") %></td>
                                            <td><%# TraducirValor(Eval("Ubicacion")) %></td>
                                            <td><%# Eval("Circulacion") %>%</td>
                                            <td><%# Eval("Superficie") == null ? "-" : Eval("Superficie", "{0:0.##} m²") %></td>
                                            <td><%# Eval("CantidadProductos") %></td>
                                            <td>
                                                <asp:LinkButton runat="server" CssClass="boton-icono" ToolTip="Editar" ClaveTitle="comun.editar"
                                                    CommandName="EditarSector" CommandArgument='<%# Eval("CodigoSector") %>' Text="Editar" Clave="comun.editar" />
                                            </td>
                                        </tr>
                                    </ItemTemplate>
                                </asp:Repeater>
                            </tbody>
                        </table>

                        <asp:Label ID="lblSinSectores" runat="server" Text="Este local todavía no tiene sectores cargados." Clave="layout.sinSectores" Visible="false" CssClass="sin-resultados" />
                    </div>
                </div>

            </div>
        </div>

        <asp:Panel ID="pnlModalSector" runat="server" data-ayuda-tema="layout.sectores" ClientIDMode="Static" CssClass="modal-fondo" Style="display: none;">
            <div class="modal-caja">
                <div class="modal-encabezado">
                    <h3>
                        <asp:Literal ID="litTituloModalSector" runat="server" Text="Nuevo Sector" /></h3>
                    <span class="modal-cerrar" onclick="cerrarModal('pnlModalSector')">&times;</span>
                </div>

                <asp:HiddenField ID="hfCodigoSector" runat="server" />
                <asp:HiddenField ID="hfEsEdicionSector" runat="server" Value="false" />

                <div class="grupo-campo">
                    <asp:Label runat="server" Text="Nombre del Sector *" AssociatedControlID="tbNombreSector" Clave="layout.nombreSector" />
                    <asp:TextBox ID="tbNombreSector" runat="server" CssClass="modal-campo" placeholder="Ej: Perfumería" ClavePlaceholder="layout.ejSector" />
                    <asp:RequiredFieldValidator runat="server" ControlToValidate="tbNombreSector" CssClass="campo-error"
                        ErrorMessage="Ingrese el nombre del sector" Clave="layout.errNombreSector" Display="Dynamic" ValidationGroup="vgSector" />
                </div>

                <div class="grupo-campo">
                    <asp:Label runat="server" Text="Tipo de sector" AssociatedControlID="ddlTipoSector" Clave="layout.tipoSector" />
                    <asp:DropDownList ID="ddlTipoSector" runat="server" CssClass="modal-campo">
                        <asp:ListItem Text="Frutería" Value="Frutería" Clave="valor.fruteria" />
                        <asp:ListItem Text="Carnicería" Value="Carnicería" Clave="valor.carniceria" />
                        <asp:ListItem Text="Lácteos" Value="Lácteos" Clave="valor.lacteos" />
                        <asp:ListItem Text="Panadería" Value="Panadería" Clave="valor.panaderia" />
                        <asp:ListItem Text="Bebidas" Value="Bebidas" Clave="valor.bebidas" />
                        <asp:ListItem Text="Almacén" Value="Almacén" Clave="valor.almacen" />
                        <asp:ListItem Text="Limpieza" Value="Limpieza" Clave="valor.limpieza" />
                        <asp:ListItem Text="Perfumería" Value="Perfumería" Clave="valor.perfumeria" />
                        <asp:ListItem Text="Electrónica" Value="Electrónica" Clave="valor.electronica" />
                        <asp:ListItem Text="Indumentaria" Value="Indumentaria" Clave="valor.indumentaria" />
                        <asp:ListItem Text="Otro" Value="Otro" Clave="valor.otro" />
                    </asp:DropDownList>
                </div>

                <div class="fila-formulario">
                    <div class="grupo-campo">
                        <asp:Label runat="server" Text="Circulación estimada (%)" AssociatedControlID="tbCirculacionSector" Clave="layout.circulacion" />
                        <asp:TextBox ID="tbCirculacionSector" runat="server" CssClass="modal-campo" TextMode="Number" step="any" min="0" max="100" />
                    </div>
                    <div class="grupo-campo">
                        <asp:Label runat="server" Text="Superficie (m²)" AssociatedControlID="tbSuperficieSector" Clave="layout.superficie" />
                        <asp:TextBox ID="tbSuperficieSector" runat="server" CssClass="modal-campo" TextMode="Number" step="any" min="0" />
                    </div>
                </div>
                <div class="fila-formulario">
                    <div class="grupo-campo">
                        <asp:Label runat="server" Text="Ubicación" AssociatedControlID="ddlUbicacionSector" Clave="layout.colUbicacion" />
                        <asp:DropDownList ID="ddlUbicacionSector" runat="server" CssClass="modal-campo">
                            <asp:ListItem Text="Frente - Izquierda" Value="Frente - Izquierda" Clave="valor.frenteIzquierda" />
                            <asp:ListItem Text="Frente - Centro" Value="Frente - Centro" Clave="valor.frenteCentro" />
                            <asp:ListItem Text="Frente - Derecha" Value="Frente - Derecha" Clave="valor.frenteDerecha" />
                            <asp:ListItem Text="Centro - Izquierda" Value="Centro - Izquierda" Clave="valor.centroIzquierda" />
                            <asp:ListItem Text="Centro - Centro" Value="Centro - Centro" Clave="valor.centroCentro" />
                            <asp:ListItem Text="Centro - Derecha" Value="Centro - Derecha" Clave="valor.centroDerecha" />
                            <asp:ListItem Text="Fondo - Izquierda" Value="Fondo - Izquierda" Clave="valor.fondoIzquierda" />
                            <asp:ListItem Text="Fondo - Centro" Value="Fondo - Centro" Clave="valor.fondoCentro" />
                            <asp:ListItem Text="Fondo - Derecha" Value="Fondo - Derecha" Clave="valor.fondoDerecha" />
                        </asp:DropDownList>
                    </div>
                </div>
                <asp:Label ID="lblNotaPlano" runat="server" CssClass="texto-secundario" Visible="false" Clave="plano.notaSector"
                    Text="La superficie y la ubicación se calculan del plano vigente: para cambiarlas, editá el plano." />
                <asp:Label ID="lblNotaConteos" runat="server" CssClass="texto-secundario" style="display: block;" Visible="false" Clave="integracion.notaSector"
                    Text="La circulación se calcula con los conteos de personas que llegan por la integración." />

                <div class="grupo-campo">
                    <asp:Label runat="server" Text="Descripción" AssociatedControlID="tbDescripcionSector" Clave="comun.descripcion" />
                    <asp:TextBox ID="tbDescripcionSector" runat="server" CssClass="modal-campo" TextMode="MultiLine" Rows="3" />
                </div>

                <div class="modal-botones">
                    <asp:Button ID="btnCancelarSector" runat="server" CssClass="modal-boton-cancelar"
                        Text="Cancelar" Clave="comun.cancelar" OnClick="btnCancelarSector_Click" CausesValidation="false" />
                    <asp:Button ID="btnGuardarSector" runat="server" CssClass="modal-boton-guardar"
                        Text="Crear Sector" OnClick="btnGuardarSector_Click" ValidationGroup="vgSector" />
                </div>
            </div>
        </asp:Panel>
        <asp:Panel ID="pnlDetalleLayout" runat="server" ClientIDMode="Static" CssClass="modal-fondo" Style="display: none;">
            <div class="modal-caja">
                <div class="modal-encabezado">
                    <h3>
                        <asp:Literal ID="litNombreDetalle" runat="server" /></h3>
                    <span class="modal-cerrar" onclick="cerrarModal('pnlDetalleLayout')">&times;</span>
                </div>
                <p>
                    <strong runat="server" Clave="layout.fecha">Fecha:</strong>
                    <asp:Literal ID="litFechaDetalle" runat="server" />
                </p>
                <p>
                    <strong runat="server" Clave="layout.estado">Estado:</strong>
                    <asp:Literal ID="litEstadoDetalle" runat="server" />
                </p>
                <p>
                    <strong runat="server" Clave="layout.descripcion">Descripción:</strong>
                    <asp:Literal ID="litDescripcionDetalle" runat="server" />
                </p>
                <asp:PlaceHolder ID="phPreview" runat="server" />
                <div class="modal-botones">
                    <asp:Button runat="server" CssClass="modal-boton-cancelar" Text="Cerrar" Clave="comun.cerrar"
                        OnClientClick="cerrarModal('pnlDetalleLayout'); return false;" />
                </div>
            </div>
        </asp:Panel>
    </form>
</body>
</html>
