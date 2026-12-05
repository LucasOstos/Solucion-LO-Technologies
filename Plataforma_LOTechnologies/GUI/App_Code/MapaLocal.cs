using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web;
using BE;

/// <summary>
/// Mapa del local en HTML. Si el layout tiene plano dibujado, se dibuja la grilla real (GenerarPlano);
/// si no (layouts viejos cargados como imagen), la grilla de 3 x 3 zonas sobre la imagen (Generar).
/// </summary>

public class SectorMapa
{
    public int CodigoSector { get; set; }
    public string Nombre { get; set; }
    public string Ubicacion { get; set; }
    public decimal? Valor { get; set; }
    public string ValorTexto { get; set; }
}
public static class MapaLocal
{
    private static readonly string[] FILAS = { "Fondo", "Centro", "Frente" };          // de arriba hacia abajo: el frente (entrada) abajo
    private static readonly string[] COLUMNAS = { "Izquierda", "Centro", "Derecha" };
    private static readonly string[] EXTENSIONES_IMAGEN = { ".png", ".jpg", ".jpeg" };
    public const int NIVELES = 5;
    public static string ObtenerUrlImagen(LayoutBE pLayout, Func<string, string> pResolverUrl)
    {
        if (pLayout == null || string.IsNullOrEmpty(pLayout.NombreArchivo)) return null;
        string extension = System.IO.Path.GetExtension(pLayout.NombreArchivo).ToLowerInvariant();
        if (!EXTENSIONES_IMAGEN.Contains(extension)) return null;
        return pResolverUrl("~/Subidas/Layouts/" + pLayout.NombreArchivo);
    }
    public static string Generar(string pUrlImagen, string pNombreLayout, List<SectorMapa> pSectores, Func<string, string> pTraducir,
                                 decimal? pMinimo = null, decimal? pMaximo = null)
    {
        List<decimal> valores = pSectores.Where(s => s.Valor != null).Select(s => s.Valor.Value).ToList();
        decimal minimo = pMinimo ?? (valores.Count > 0 ? valores.Min() : 0);
        decimal maximo = pMaximo ?? (valores.Count > 0 ? valores.Max() : 0);

        var sb = new StringBuilder();
        sb.Append("<div class='mapa-local'>");
        sb.Append("<div class='mapa-plano").Append(pUrlImagen == null ? " mapa-sin-imagen" : "").Append("'>");
        if (pUrlImagen != null)
        {
            sb.Append("<img class='mapa-imagen' src='").Append(HttpUtility.HtmlAttributeEncode(pUrlImagen))
              .Append("' alt='").Append(HttpUtility.HtmlAttributeEncode(pNombreLayout ?? "")).Append("' />");
        }
        sb.Append("<div class='mapa-grilla'>");
        foreach (string fila in FILAS)
        {
            foreach (string columna in COLUMNAS)
            {
                string ubicacion = fila + " - " + columna;
                sb.Append("<div class='mapa-celda' title='").Append(HttpUtility.HtmlAttributeEncode(TraducirUbicacion(ubicacion, pTraducir))).Append("'>");
                foreach (SectorMapa sector in pSectores.Where(s => s.Ubicacion == ubicacion))
                {
                    AgregarSector(sb, sector, CalcularNivel(sector.Valor, minimo, maximo), pTraducir);
                }
                sb.Append("</div>");
            }
        }
        sb.Append("</div></div>");
        // Pie: orientación del plano y referencia de colores
        sb.Append("<div class='mapa-pie'>");
        sb.Append("<span class='texto-secundario'>&#8593; ").Append(Html(pTraducir("mapa.fondo")))
          .Append(" &middot; &#8595; ").Append(Html(pTraducir("mapa.frente"))).Append("</span>");
        sb.Append("<span class='mapa-leyenda'><span class='texto-secundario'>").Append(Html(pTraducir("mapa.menor"))).Append("</span>");
        for (int nivel = 1; nivel <= NIVELES; nivel++) sb.Append("<span class='mapa-leyenda-caja mapa-nivel-").Append(nivel).Append("'></span>");
        sb.Append("<span class='texto-secundario'>").Append(Html(pTraducir("mapa.mayor"))).Append("</span></span>");
        sb.Append("</div>");

        List<string> sinUbicacion = pSectores.Where(s => !FILAS.Any(f => (s.Ubicacion ?? "").StartsWith(f + " - "))).Select(s => s.Nombre).ToList();
        if (sinUbicacion.Count > 0)
        {
            sb.Append("<p class='texto-secundario mapa-nota'>")
              .Append(Html(string.Format(pTraducir("mapa.sinUbicacion"), string.Join(", ", sinUbicacion)))).Append("</p>");
        }
        if (pUrlImagen == null)
        {
            sb.Append("<p class='texto-secundario mapa-nota'>").Append(Html(pTraducir("mapa.sinPlano"))).Append("</p>");
        }
        sb.Append("</div>");
        return sb.ToString();
    }
    private static void AgregarSector(StringBuilder pSb, SectorMapa pSector, int pNivel, Func<string, string> pTraducir)
    {
        string valor = pSector.Valor == null ? pTraducir("mapa.sinDato") : pSector.ValorTexto;
        pSb.Append("<span class='mapa-sector mapa-nivel-").Append(pNivel).Append("'>")
           .Append("<span class='mapa-sector-nombre'>").Append(Html(pSector.Nombre)).Append("</span>")
           .Append("<span class='mapa-sector-valor'>").Append(Html(valor)).Append("</span>")
           .Append("</span>");
    }
    #region Plano dibujado
    // Colores fijos de cada sector en el editor y en los planos sin indicador (se asignan por orden de código de sector)
    public static readonly string[] COLORES_SECTOR =
    {
        "#8ecae6", "#ffb703", "#a7c957", "#f4a261", "#cdb4db", "#90be6d",
        "#f28482", "#84a59d", "#ffd6a5", "#bde0fe", "#e9c46a", "#d4a5a5"
    };
    public static string ColorSector(int pIndice)
    {
        return COLORES_SECTOR[Math.Abs(pIndice) % COLORES_SECTOR.Length];
    }
    // Colores de los sectores del local: mismo orden siempre (por código), así un sector tiene el mismo color en todas las pantallas
    public static Dictionary<int, string> ColoresPorSector(IEnumerable<int> pCodigosSector)
    {
        return pCodigosSector.Distinct().OrderBy(c => c).Select((codigo, i) => new { codigo, i }).ToDictionary(x => x.codigo, x => ColorSector(x.i));
    }

    /// <summary>
    /// Dibuja el plano real del local. Con pColorPorSector = true cada sector tiene su color (vista del plano);
    /// si no, el color indica el valor del indicador (de rojo = menor a verde = mayor) y el valor va escrito.
    /// </summary>
    public static string GenerarPlano(PlanoLocal pPlano, List<SectorMapa> pSectores, Func<string, string> pTraducir,
                                      decimal? pMinimo = null, decimal? pMaximo = null, bool pColorPorSector = false)
    {
        List<decimal> valores = pSectores.Where(s => s.Valor != null).Select(s => s.Valor.Value).ToList();
        decimal minimo = pMinimo ?? (valores.Count > 0 ? valores.Min() : 0);
        decimal maximo = pMaximo ?? (valores.Count > 0 ? valores.Max() : 0);
        Dictionary<int, SectorMapa> porCodigo = pSectores.GroupBy(s => s.CodigoSector).ToDictionary(g => g.Key, g => g.First());
        Dictionary<int, string> colores = ColoresPorSector(pSectores.Select(s => s.CodigoSector));
        string grilla = string.Format(CultureInfo.InvariantCulture, "grid-template-columns:repeat({0},1fr);grid-template-rows:repeat({1},1fr);aspect-ratio:{0}/{1};",
                                      pPlano.Columnas, pPlano.Filas);

        var sb = new StringBuilder();
        sb.Append("<div class='mapa-local'>");
        sb.Append("<div class='plano-mapa' style='").Append(grilla).Append("'>");
        // 1) Celdas (fondo de color)
        foreach (CeldaPlano celda in pPlano.Celdas)
        {
            if (celda.Fila >= pPlano.Filas || celda.Columna >= pPlano.Columnas) continue;
            string clase = "plano-celda plano-" + celda.Tipo.ToLowerInvariant();
            string estilo = Posicion(celda.Fila, celda.Fila, celda.Columna, celda.Columna);
            SectorMapa sector;
            if (celda.Tipo == CeldaPlano.TIPO_SECTOR && celda.CodigoSector != null && porCodigo.TryGetValue(celda.CodigoSector.Value, out sector))
            {
                if (pColorPorSector) estilo += "background-color:" + colores[sector.CodigoSector] + ";";
                else clase += " mapa-nivel-" + CalcularNivel(sector.Valor, minimo, maximo);
            }
            sb.Append("<div class='").Append(clase).Append("' style='").Append(estilo).Append("'></div>");
        }
        // 2) Etiquetas: una por sector, centrada en el rectángulo que ocupa
        foreach (var grupo in pPlano.Celdas.Where(c => c.Tipo == CeldaPlano.TIPO_SECTOR && c.CodigoSector != null).GroupBy(c => c.CodigoSector.Value))
        {
            SectorMapa sector;
            if (!porCodigo.TryGetValue(grupo.Key, out sector)) continue;
            sb.Append("<div class='plano-etiqueta' style='").Append(Posicion(grupo.Min(c => c.Fila), grupo.Max(c => c.Fila), grupo.Min(c => c.Columna), grupo.Max(c => c.Columna))).Append("'>")
              .Append("<span class='mapa-sector-nombre'>").Append(Html(sector.Nombre)).Append("</span>");
            if (!pColorPorSector)
            {
                string valor = sector.Valor == null ? pTraducir("mapa.sinDato") : sector.ValorTexto;
                sb.Append("<span class='mapa-sector-valor'>").Append(Html(valor)).Append("</span>");
            }
            sb.Append("</div>");
        }
        AgregarEtiquetaTipo(sb, pPlano, CeldaPlano.TIPO_ENTRADA, "&#9650; " + Html(pTraducir("plano.entrada")));
        AgregarEtiquetaTipo(sb, pPlano, CeldaPlano.TIPO_CAJAS, Html(pTraducir("plano.cajas")));
        sb.Append("</div>");

        // Pie: orientación y referencias
        sb.Append("<div class='mapa-pie'>");
        sb.Append("<span class='texto-secundario'>&#8593; ").Append(Html(pTraducir("mapa.fondo")))
          .Append(" &middot; &#8595; ").Append(Html(pTraducir("mapa.frente"))).Append(" &middot; ")
          .Append(Html(pTraducir("plano.escala").Replace("{0}", pPlano.MetrosPorCelda.ToString("0.##", CultureInfo.CurrentCulture)))).Append("</span>");
        if (!pColorPorSector)
        {
            sb.Append("<span class='mapa-leyenda'><span class='texto-secundario'>").Append(Html(pTraducir("mapa.menor"))).Append("</span>");
            for (int nivel = 1; nivel <= NIVELES; nivel++) sb.Append("<span class='mapa-leyenda-caja mapa-nivel-").Append(nivel).Append("'></span>");
            sb.Append("<span class='texto-secundario'>").Append(Html(pTraducir("mapa.mayor"))).Append("</span></span>");
        }
        sb.Append("</div>");
        HashSet<int> dibujados = new HashSet<int>(pPlano.Celdas.Where(c => c.CodigoSector != null).Select(c => c.CodigoSector.Value));
        List<string> sinDibujar = pSectores.Where(s => !dibujados.Contains(s.CodigoSector)).Select(s => s.Nombre).ToList();
        if (sinDibujar.Count > 0)
        {
            sb.Append("<p class='texto-secundario mapa-nota'>")
              .Append(Html(pTraducir("plano.notaSinDibujar").Replace("{0}", string.Join(", ", sinDibujar)))).Append("</p>");
        }
        sb.Append("</div>");
        return sb.ToString();
    }
    // Una sola etiqueta para todas las celdas de un tipo (entrada, cajas), sobre la primera zona continua
    private static void AgregarEtiquetaTipo(StringBuilder pSb, PlanoLocal pPlano, string pTipo, string pTextoHtml)
    {
        foreach (var fila in pPlano.Celdas.Where(c => c.Tipo == pTipo).GroupBy(c => c.Fila).OrderBy(g => g.Key))
        {
            List<int> columnas = fila.Select(c => c.Columna).OrderBy(c => c).ToList();
            int fin = columnas[0];
            while (columnas.Contains(fin + 1)) fin++;
            pSb.Append("<div class='plano-etiqueta plano-etiqueta-").Append(pTipo.ToLowerInvariant()).Append("' style='")
               .Append(Posicion(fila.Key, fila.Key, columnas[0], fin)).Append("'><span>").Append(pTextoHtml).Append("</span></div>");
            return;
        }
    }
    private static string Posicion(int pFilaDesde, int pFilaHasta, int pColumnaDesde, int pColumnaHasta)
    {
        return string.Format(CultureInfo.InvariantCulture, "grid-row:{0}/{1};grid-column:{2}/{3};", pFilaDesde + 1, pFilaHasta + 2, pColumnaDesde + 1, pColumnaHasta + 2);
    }
    #endregion
    public static int CalcularNivel(decimal? pValor, decimal pMinimo, decimal pMaximo)
    {
        if (pValor == null) return 0;
        if (pMaximo <= pMinimo) return 3;
        decimal proporcion = (pValor.Value - pMinimo) / (pMaximo - pMinimo);
        int nivel = 1 + (int)Math.Round(Math.Max(0, Math.Min(1, proporcion)) * (NIVELES - 1), MidpointRounding.AwayFromZero);
        return nivel;
    }
    private static string TraducirUbicacion(string pUbicacion, Func<string, string> pTraducir)
    {
        string clave = ValoresTraducibles.ObtenerClave(pUbicacion);
        return clave == null ? pUbicacion : pTraducir(clave);
    }
    private static string Html(string pTexto)
    {
        return HttpUtility.HtmlEncode(pTexto ?? "");
    }
    public static string FormatearMoneda(decimal? pValor)
    {
        return pValor == null ? "" : pValor.Value.ToString("$#,##0", CultureInfo.CurrentCulture);
    }
    public static string FormatearPorcentaje(decimal? pValor)
    {
        return pValor == null ? "" : pValor.Value.ToString("0.#", CultureInfo.CurrentCulture) + "%";
    }
}