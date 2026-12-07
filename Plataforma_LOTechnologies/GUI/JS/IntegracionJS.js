// Pantalla Integración

// Copia la clave recién generada al portapapeles y avisa en el mismo botón
function copiarClave(idCampo, boton) {
    var campo = document.getElementById(idCampo);
    if (!campo) return;
    var textoOriginal = boton.getAttribute('data-original') || boton.textContent;
    boton.setAttribute('data-original', textoOriginal);
    function avisar() {
        boton.textContent = boton.getAttribute('data-copiado') || textoOriginal;
        setTimeout(function () { boton.textContent = textoOriginal; }, 2000);
    }
    if (navigator.clipboard && window.isSecureContext) {
        navigator.clipboard.writeText(campo.value).then(avisar, function () { campo.select(); });
    } else {
        campo.focus();
        campo.select();
        try { if (document.execCommand('copy')) avisar(); } catch (e) { /* queda seleccionada para copiar a mano */ }
    }
}

// "Enviando…" mientras el panel del simulador espera la respuesta del web service (envíos y modo en vivo)
window.addEventListener('load', function () {
    if (typeof Sys === 'undefined' || !Sys.WebForms) return;
    var gestor = Sys.WebForms.PageRequestManager.getInstance();
    gestor.add_beginRequest(function () {
        var aviso = document.getElementById('spanEnviando');
        if (aviso) aviso.hidden = false;
    });
    gestor.add_endRequest(function () {
        var aviso = document.getElementById('spanEnviando');
        if (aviso) aviso.hidden = true;
    });
});
