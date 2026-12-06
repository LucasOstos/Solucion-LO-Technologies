// Editor del plano del local (Layout y sectores).
// El plano es una grilla de columnas x filas; cada celda puede ser un sector, pasillo, entrada, cajas o quedar vacía.
// Se pinta con clic o arrastrando (mouse, lápiz o dedo) y también con el teclado: flechas para moverse y Espacio o Enter para pintar.
// Todo el plano se guarda como texto en el campo oculto hfPlano, que el servidor valida al guardar.
// Modo escenario (atributo data-vigente del editor con el plano vigente): el tamaño queda fijo, las celdas cambiadas se marcan
// y el resumen muestra los cambios que se van a guardar (mover al frente / al fondo, ampliar / reducir).
(function () {
    'use strict';

    var MIN_COLUMNAS = 6, MAX_COLUMNAS = 20, MIN_FILAS = 4, MAX_FILAS = 14, MIN_METROS = 0.25, MAX_METROS = 100;
    var estado = { columnas: 12, filas: 8, metros: 4, celdas: [], herramienta: 'P', pintando: false, foco: 0 };
    var sectores = [], porCodigo = {}, textos = {}, base = null, vigenteTexto = '';
    var grilla, paleta, resumen, avisos, campoOculto, tbColumnas, tbFilas, tbMetros;

    function texto(clave) {
        return textos[clave] || clave;
    }
    function crear(etiqueta, clase, contenido) {
        var elemento = document.createElement(etiqueta);
        if (clase) elemento.className = clase;
        if (contenido !== undefined) elemento.textContent = contenido;
        return elemento;
    }
    function limitar(valor, minimo, maximo, predeterminado) {
        if (isNaN(valor)) return predeterminado;
        return Math.max(minimo, Math.min(maximo, valor));
    }
    function formatear(numero) {
        return numero.toLocaleString(document.documentElement.lang || 'es', { maximumFractionDigits: 2 });
    }

    // ---------- Lectura y escritura del plano (campo oculto) ----------
    function leer(valor) {
        var partes = (valor || '').split('|');
        if (base && (partes.length !== 4 || partes[3].split(',').length !== base.length)) {
            // En un escenario el plano propuesto parte siempre del vigente, con el mismo tamaño
            partes = vigenteTexto.split('|');
        }
        if (partes.length === 4) {
            estado.columnas = limitar(parseInt(partes[0], 10), MIN_COLUMNAS, MAX_COLUMNAS, 12);
            estado.filas = limitar(parseInt(partes[1], 10), MIN_FILAS, MAX_FILAS, 8);
            estado.metros = limitar(parseFloat(partes[2]), MIN_METROS, MAX_METROS, 4);
            estado.celdas = partes[3].split(',');
        }
        var total = estado.columnas * estado.filas;
        if (estado.celdas.length !== total) {
            estado.celdas = [];
            for (var i = 0; i < total; i++) estado.celdas.push('');
        }
        // Un sector que ya no existe (o está inactivo) se borra del plano
        for (var j = 0; j < estado.celdas.length; j++) {
            var codigo = estado.celdas[j];
            if (codigo.charAt(0) === 'S' && !porCodigo[codigo]) estado.celdas[j] = '';
        }
    }
    function guardar() {
        campoOculto.value = estado.columnas + '|' + estado.filas + '|' + (Math.round(estado.metros * 100) / 100) + '|' + estado.celdas.join(',');
        actualizarResumen();
    }

    // ---------- Paleta de herramientas ----------
    function herramientas() {
        var lista = [
            { codigo: 'P', nombre: texto('pasillo'), clase: 'plano-pasillo' },
            { codigo: 'E', nombre: texto('entrada'), clase: 'plano-entrada' },
            { codigo: 'C', nombre: texto('cajas'), clase: 'plano-cajas' },
            { codigo: '', nombre: texto('borrar'), clase: 'plano-vacia' }
        ];
        sectores.forEach(function (s) {
            lista.push({ codigo: 'S' + s.c, nombre: s.n, color: s.col });
        });
        return lista;
    }
    function armarPaleta() {
        paleta.innerHTML = '';
        herramientas().forEach(function (h) {
            var boton = crear('button', 'plano-herramienta');
            boton.type = 'button';
            boton.setAttribute('role', 'radio');
            boton.setAttribute('data-herramienta', h.codigo);
            var muestra = crear('span', 'plano-muestra ' + (h.clase || ''));
            if (h.color) muestra.style.backgroundColor = h.color;
            muestra.setAttribute('aria-hidden', 'true');
            boton.appendChild(muestra);
            boton.appendChild(crear('span', 'plano-herramienta-nombre', h.nombre));
            boton.addEventListener('click', function () { elegirHerramienta(h.codigo); });
            paleta.appendChild(boton);
        });
        elegirHerramienta(estado.herramienta);
    }
    function elegirHerramienta(codigo) {
        estado.herramienta = codigo;
        var botones = paleta.querySelectorAll('.plano-herramienta');
        for (var i = 0; i < botones.length; i++) {
            var elegido = botones[i].getAttribute('data-herramienta') === codigo;
            botones[i].setAttribute('aria-checked', elegido ? 'true' : 'false');
            botones[i].classList.toggle('plano-herramienta-activa', elegido);
        }
    }

    // ---------- Grilla ----------
    function descripcionCelda(codigo) {
        if (codigo === 'P') return texto('pasillo');
        if (codigo === 'E') return texto('entrada');
        if (codigo === 'C') return texto('cajas');
        if (porCodigo[codigo]) return porCodigo[codigo].n;
        return texto('vacia');
    }
    function dibujar() {
        grilla.innerHTML = '';
        grilla.style.gridTemplateColumns = 'repeat(' + estado.columnas + ', 1fr)';
        grilla.style.gridTemplateRows = 'repeat(' + estado.filas + ', 1fr)';
        grilla.style.aspectRatio = estado.columnas + ' / ' + estado.filas;
        if (estado.foco >= estado.celdas.length) estado.foco = 0;
        for (var i = 0; i < estado.celdas.length; i++) {
            var celda = crear('div', 'plano-celda-editor');
            celda.setAttribute('role', 'gridcell');
            celda.setAttribute('data-i', i);
            celda.tabIndex = i === estado.foco ? 0 : -1;
            grilla.appendChild(celda);
            actualizarCelda(i);
        }
    }
    function actualizarCelda(i) {
        var celda = grilla.children[i];
        if (!celda) return;
        var codigo = estado.celdas[i];
        var cambiada = base !== null && base[i] !== codigo;
        var fila = Math.floor(i / estado.columnas) + 1, columna = (i % estado.columnas) + 1;
        celda.className = 'plano-celda-editor';
        celda.style.backgroundColor = '';
        celda.textContent = '';
        if (codigo === 'P') celda.classList.add('plano-pasillo');
        else if (codigo === 'E') { celda.classList.add('plano-entrada'); celda.textContent = '▲'; }
        else if (codigo === 'C') celda.classList.add('plano-cajas');
        else if (porCodigo[codigo]) {
            celda.classList.add('plano-sector');
            celda.style.backgroundColor = porCodigo[codigo].col;
            celda.textContent = porCodigo[codigo].n.substring(0, 2);
        }
        else celda.classList.add('plano-vacia');
        if (cambiada) celda.classList.add('plano-celda-cambiada');
        var descripcion = texto('fila') + ' ' + fila + ', ' + texto('columna') + ' ' + columna + ': ' + descripcionCelda(codigo)
            + (cambiada ? ' (' + texto('celdaCambiada') + ')' : '');
        celda.setAttribute('aria-label', descripcion);
        celda.title = descripcion;
    }
    function pintar(i) {
        if (i < 0 || i >= estado.celdas.length || estado.celdas[i] === estado.herramienta) return;
        estado.celdas[i] = estado.herramienta;
        actualizarCelda(i);
        guardar();
    }
    function indiceDesdeEvento(e) {
        var elemento = document.elementFromPoint(e.clientX, e.clientY);
        if (!elemento || !elemento.hasAttribute('data-i') || !grilla.contains(elemento)) return -1;
        return parseInt(elemento.getAttribute('data-i'), 10);
    }
    function moverFoco(nuevo) {
        if (nuevo < 0 || nuevo >= estado.celdas.length) return;
        grilla.children[estado.foco].tabIndex = -1;
        estado.foco = nuevo;
        grilla.children[nuevo].tabIndex = 0;
        grilla.children[nuevo].focus();
    }
    function cambiarTamanio() {
        if (base) return;
        var columnas = limitar(parseInt(tbColumnas.value, 10), MIN_COLUMNAS, MAX_COLUMNAS, estado.columnas);
        var filas = limitar(parseInt(tbFilas.value, 10), MIN_FILAS, MAX_FILAS, estado.filas);
        tbColumnas.value = columnas;
        tbFilas.value = filas;
        if (columnas === estado.columnas && filas === estado.filas) return;
        // Lo dibujado se conserva en su lugar; lo que queda afuera de la grilla nueva se pierde
        var nuevas = [];
        for (var f = 0; f < filas; f++) {
            for (var c = 0; c < columnas; c++) {
                nuevas.push(f < estado.filas && c < estado.columnas ? estado.celdas[f * estado.columnas + c] : '');
            }
        }
        estado.columnas = columnas;
        estado.filas = filas;
        estado.celdas = nuevas;
        estado.foco = 0;
        dibujar();
        guardar();
    }
    function cambiarMetros() {
        estado.metros = limitar(parseFloat((tbMetros.value || '').replace(',', '.')), MIN_METROS, MAX_METROS, estado.metros);
        tbMetros.value = estado.metros;
        guardar();
    }

    // ---------- Resumen y avisos (se recalculan con cada cambio) ----------
    // Por cada sector dibujado: cantidad de celdas y pasos desde la entrada más cercana (null = sin acceso).
    // Es el mismo cálculo que hace el servidor (GeometriaPlano.CalcularMetricas).
    function metricas(celdas) {
        var total = celdas.length, pasos = [], cola = [], i, resultado = {};
        for (i = 0; i < total; i++) {
            pasos.push(-1);
            if (celdas[i] === 'E') { pasos[i] = 0; cola.push(i); }
        }
        function vecinos(k) {
            var f = Math.floor(k / estado.columnas), c = k % estado.columnas, lista = [];
            if (f > 0) lista.push(k - estado.columnas);
            if (f < estado.filas - 1) lista.push(k + estado.columnas);
            if (c > 0) lista.push(k - 1);
            if (c < estado.columnas - 1) lista.push(k + 1);
            return lista;
        }
        while (cola.length > 0) {
            var actual = cola.shift();
            vecinos(actual).forEach(function (v) {
                var codigo = celdas[v];
                if (pasos[v] === -1 && (codigo === 'P' || codigo === 'E')) { pasos[v] = pasos[actual] + 1; cola.push(v); }
            });
        }
        for (i = 0; i < total; i++) {
            var codigo = celdas[i];
            if (codigo.charAt(0) !== 'S') continue;
            var m = resultado[codigo] || (resultado[codigo] = { celdas: 0, pasos: null });
            m.celdas++;
            vecinos(i).forEach(function (v) {
                if (pasos[v] >= 0 && (m.pasos === null || pasos[v] + 1 < m.pasos)) m.pasos = pasos[v] + 1;
            });
        }
        return resultado;
    }
    function sectoresSinAcceso() {
        var actuales = metricas(estado.celdas);
        return Object.keys(actuales).filter(function (k) { return porCodigo[k] && actuales[k].pasos === null; }).map(function (k) { return porCodigo[k].n; });
    }
    // Cambios contra el plano vigente, con el mismo criterio que GeometriaPlano.CompararPlanos
    function cambiosContraBase() {
        var antes = metricas(base), despues = metricas(estado.celdas), cambios = [], quitados = [];
        Object.keys(antes).forEach(function (k) { if (!despues[k] && porCodigo[k]) quitados.push(porCodigo[k].n); });
        sectores.forEach(function (s) {
            var k = 'S' + s.c, a = antes[k], d = despues[k];
            if (!d) return;
            var celdasAntes = a ? a.celdas : 0;
            if (d.celdas > celdasAntes) cambios.push(s.n + ': ' + texto('ampliar'));
            else if (d.celdas < celdasAntes) cambios.push(s.n + ': ' + texto('reducir'));
            if (a && a.pasos !== null && d.pasos !== null) {
                if (d.pasos < a.pasos) cambios.push(s.n + ': ' + texto('moverFrente'));
                else if (d.pasos > a.pasos) cambios.push(s.n + ': ' + texto('moverFondo'));
            }
        });
        return { cambios: cambios, quitados: quitados };
    }
    function mostrarCambios() {
        var resultado = cambiosContraBase();
        resumen.appendChild(crear('p', 'plano-resumen-total', texto('cambiosTitulo')));
        if (resultado.cambios.length === 0) {
            resumen.appendChild(crear('p', 'texto-secundario', texto('sinCambiosPlano')));
        } else {
            var lista = crear('ul', 'plano-cambios-lista');
            resultado.cambios.forEach(function (c) { lista.appendChild(crear('li', null, c)); });
            resumen.appendChild(lista);
        }
        var restablecer = crear('button', 'boton-secundario plano-restablecer', texto('restablecer'));
        restablecer.type = 'button';
        restablecer.addEventListener('click', function () {
            estado.celdas = base.slice();
            dibujar();
            guardar();
        });
        resumen.appendChild(restablecer);
        return resultado.quitados;
    }
    function actualizarResumen() {
        var conteo = {}, ocupadas = 0, entradas = 0;
        estado.celdas.forEach(function (codigo) {
            if (codigo !== '') ocupadas++;
            if (codigo === 'E') entradas++;
            if (porCodigo[codigo]) conteo[codigo] = (conteo[codigo] || 0) + 1;
        });
        resumen.innerHTML = '';
        var total = crear('p', 'plano-resumen-total');
        total.textContent = texto('superficieDibujada').replace('{0}', formatear(ocupadas * estado.metros)).replace('{1}', ocupadas).replace('{2}', formatear(estado.metros));
        resumen.appendChild(total);
        var lista = crear('ul', 'plano-resumen-lista');
        sectores.forEach(function (s) {
            var cantidad = conteo['S' + s.c] || 0;
            var item = crear('li');
            var muestra = crear('span', 'plano-muestra');
            muestra.style.backgroundColor = s.col;
            muestra.setAttribute('aria-hidden', 'true');
            item.appendChild(muestra);
            item.appendChild(document.createTextNode(s.n + ': ' + (cantidad === 0 ? texto('sinDibujar') : formatear(cantidad * estado.metros) + ' m²')));
            lista.appendChild(item);
        });
        resumen.appendChild(lista);
        var quitados = base ? mostrarCambios() : [];

        var mensajes = [];
        if (quitados.length > 0) mensajes.push(texto('avisoSectorQuitado').replace('{0}', quitados.join(', ')));
        if (entradas === 0) mensajes.push(texto('avisoSinEntrada'));
        var sinAcceso = sectoresSinAcceso();
        if (sinAcceso.length > 0) mensajes.push(texto('avisoSinAcceso').replace('{0}', sinAcceso.join(', ')));
        avisos.innerHTML = '';
        mensajes.forEach(function (m) { avisos.appendChild(crear('p', 'plano-aviso', m)); });
    }

    // ---------- Eventos ----------
    function conectarEventos() {
        grilla.addEventListener('pointerdown', function (e) {
            var i = indiceDesdeEvento(e);
            if (i < 0) return;
            e.preventDefault();
            estado.pintando = true;
            moverFoco(i);
            pintar(i);
        });
        grilla.addEventListener('pointermove', function (e) {
            if (!estado.pintando) return;
            pintar(indiceDesdeEvento(e));
        });
        window.addEventListener('pointerup', function () { estado.pintando = false; });
        window.addEventListener('pointercancel', function () { estado.pintando = false; });
        grilla.addEventListener('keydown', function (e) {
            var i = estado.foco, columnas = estado.columnas;
            switch (e.key) {
                case 'ArrowRight': if (i % columnas < columnas - 1) moverFoco(i + 1); break;
                case 'ArrowLeft': if (i % columnas > 0) moverFoco(i - 1); break;
                case 'ArrowDown': moverFoco(i + columnas); break;
                case 'ArrowUp': moverFoco(i - columnas); break;
                case ' ':
                case 'Enter': pintar(i); break;
                default: return;
            }
            e.preventDefault();
        });
        if (tbColumnas) tbColumnas.addEventListener('change', cambiarTamanio);
        if (tbFilas) tbFilas.addEventListener('change', cambiarTamanio);
        if (tbMetros) tbMetros.addEventListener('change', cambiarMetros);
    }

    function iniciar() {
        var editor = document.getElementById('planoEditor');
        if (!editor) return;
        grilla = document.getElementById('planoGrilla');
        paleta = document.getElementById('planoPaleta');
        resumen = document.getElementById('planoResumen');
        avisos = document.getElementById('planoAvisos');
        campoOculto = document.getElementById('hfPlano');
        tbColumnas = document.getElementById('tbColumnas');
        tbFilas = document.getElementById('tbFilas');
        tbMetros = document.getElementById('tbMetrosCelda');
        try {
            sectores = JSON.parse(editor.getAttribute('data-sectores') || '[]');
            textos = JSON.parse(editor.getAttribute('data-textos') || '{}');
        } catch (error) {
            sectores = [];
            textos = {};
        }
        sectores.forEach(function (s) { porCodigo['S' + s.c] = s; });
        vigenteTexto = editor.getAttribute('data-vigente') || '';
        if (vigenteTexto) {
            var partesBase = vigenteTexto.split('|');
            if (partesBase.length === 4) base = partesBase[3].split(',');
        }
        leer(campoOculto.value);
        if (base && base.length !== estado.celdas.length) base = null;
        if (tbColumnas) tbColumnas.value = estado.columnas;
        if (tbFilas) tbFilas.value = estado.filas;
        if (tbMetros) tbMetros.value = estado.metros;
        armarPaleta();
        dibujar();
        conectarEventos();
        guardar();
    }
    document.addEventListener('DOMContentLoaded', iniciar);
})();
