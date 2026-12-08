// Panel "Ver cálculo" (App_Code/PanelCalculo.cs): lo abren los botones con data-calculo="codigo".
// data-resaltar marca en la tabla y en el gráfico el sector o producto del que se habla.
(function () {
    var ultimoBoton = null;

    function abrir(boton) {
        var fondo = document.getElementById('calculo-' + boton.getAttribute('data-calculo'));
        if (!fondo) return;
        ultimoBoton = boton;
        var resaltar = boton.getAttribute('data-resaltar');
        var etiqueta = null;
        fondo.querySelectorAll('tr[data-codigo]').forEach(function (fila) {
            var marcada = resaltar !== null && fila.getAttribute('data-codigo') === resaltar;
            fila.classList.toggle('calc-resaltado', marcada);
            if (marcada) {
                var celda = fila.querySelector('th');
                etiqueta = celda ? celda.firstChild.textContent.trim() : null;
            }
        });
        fondo.querySelectorAll('.calc-punto').forEach(function (punto) {
            punto.classList.toggle('calc-resaltado', etiqueta !== null && punto.getAttribute('data-etiqueta') === etiqueta);
        });
        fondo.hidden = false;
        document.body.classList.add('calc-abierto');
        fondo.querySelector('.calc-caja').focus();
    }

    function cerrar(fondo) {
        fondo.hidden = true;
        document.body.classList.remove('calc-abierto');
        if (ultimoBoton) ultimoBoton.focus();
    }

    document.addEventListener('click', function (e) {
        var boton = e.target.closest('[data-calculo]');
        if (boton) { e.preventDefault(); abrir(boton); return; }
        if (e.target.closest('.calc-cerrar')) { cerrar(e.target.closest('.calc-fondo')); return; }
        if (e.target.classList && e.target.classList.contains('calc-fondo')) cerrar(e.target);
    });
    document.addEventListener('keydown', function (e) {
        var abierto = document.querySelector('.calc-fondo:not([hidden])');
        if (!abierto) return;
        if (e.key === 'Escape') { cerrar(abierto); return; }
        // El foco no sale del panel mientras está abierto
        if (e.key === 'Tab') {
            var enfocables = abierto.querySelectorAll('button, [href], summary, [tabindex]:not([tabindex="-1"])');
            if (enfocables.length === 0) return;
            var primero = enfocables[0], ultimo = enfocables[enfocables.length - 1];
            if (e.shiftKey && document.activeElement === primero) { e.preventDefault(); ultimo.focus(); }
            else if (!e.shiftKey && document.activeElement === ultimo) { e.preventDefault(); primero.focus(); }
        }
    });
})();
