using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web;
using BE;

/// <summary>
/// Dibuja en SVG el gráfico de un ResultadoAnalisis para el panel "Ver cálculo" (en el navegador, sin imágenes):
/// - dispersión: un punto por sector y la recta ajustada;
/// - serie: valores en el tiempo, la recta y la banda de la proyección;
/// - barras: una barra por elemento (valores negativos hacia abajo) y, si hay, la curva acumulada.
/// Los colores no son el único dato: cada punto lleva su nombre y la tabla del panel tiene todos los números.
/// </summary>
public static class GraficoSvg
{
    private const int ANCHO = 640, ALTO = 300;
    private const int IZQ = 70, DER = 20, ARR = 16, ABA = 44;
    private static readonly Dictionary<string, string> COLORES = new Dictionary<string, string>
    {
        { "arriba", "#1f9d55" }, { "abajo", "#d64545" }, { "normal", "#2f6bff" }, { "proyeccion", "#94a3b8" },
        { "A", "#1f9d55" }, { "B", "#d69e2e" }, { "C", "#94a3b8" }
    };

    public static string Generar(GraficoAnalisis pGrafico, Func<string, string> pTraducir, string pTitulo)
    {
        if (pGrafico == null || pGrafico.Puntos.Count == 0) return "";
        var sb = new StringBuilder();
        sb.Append("<svg class=\"calc-svg\" viewBox=\"0 0 ").Append(ANCHO).Append(' ').Append(ALTO)
          .Append("\" role=\"img\" aria-label=\"").Append(HttpUtility.HtmlAttributeEncode(pTitulo)).Append("\" xmlns=\"http://www.w3.org/2000/svg\">");
        sb.Append("<title>").Append(HttpUtility.HtmlEncode(pTitulo)).Append("</title>");
        switch (pGrafico.Tipo)
        {
            case GraficoAnalisis.BARRAS: Barras(sb, pGrafico, pTraducir); break;
            default: Cartesiano(sb, pGrafico, pTraducir); break;
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    #region Dispersión y serie
    // Nombres de los puntos de una dispersión sin que se pisen: los puntos que caen en el mismo lugar
    // comparten un solo nombre ("A, B") y los nombres que se superponen se corren hacia abajo.
    private const double ALTO_NOMBRE = 13, ANCHO_LETRA = 6.3;
    private class NombrePunto { public double X, Y, Ancho; public bool Izquierda; public string Texto, Completo; }
    private static void NombresDePuntos(StringBuilder sb, List<PuntoGrafico> pPuntos, Func<decimal, double> px, Func<decimal, double> py)
    {
        var nombres = new List<NombrePunto>();
        foreach (var grupo in pPuntos.Where(p => !string.IsNullOrEmpty(p.Etiqueta))
                                     .GroupBy(p => Math.Round(px(p.X) / 4) + "|" + Math.Round(py(p.Y) / 4)))
        {
            PuntoGrafico primero = grupo.First();
            string completo = string.Join(", ", grupo.Select(p => p.Etiqueta).Distinct());
            string texto = Recortar(completo, 30);
            double x = px(primero.X), ancho = texto.Length * ANCHO_LETRA;
            bool izquierda = x + 8 + ancho > ANCHO - 4; // cerca del borde derecho va a la izquierda del punto
            nombres.Add(new NombrePunto { X = izquierda ? x - 8 - ancho : x + 8, Y = py(primero.Y) - 6, Ancho = ancho, Izquierda = izquierda, Texto = texto, Completo = completo });
        }
        var ubicados = new List<NombrePunto>();
        foreach (NombrePunto n in nombres.OrderBy(n => n.Y))
        {
            bool choca = true;
            for (int intento = 0; choca && intento < 8; intento++)
            {
                choca = ubicados.Any(u => n.X < u.X + u.Ancho && u.X < n.X + n.Ancho && Math.Abs(n.Y - u.Y) < ALTO_NOMBRE);
                if (choca) n.Y = ubicados.Where(u => n.X < u.X + u.Ancho && u.X < n.X + n.Ancho && Math.Abs(n.Y - u.Y) < ALTO_NOMBRE).Max(u => u.Y) + ALTO_NOMBRE;
            }
            ubicados.Add(n);
            sb.AppendFormat(CultureInfo.InvariantCulture, "<text class=\"calc-punto-nombre\" x=\"{0:0.#}\" y=\"{1:0.#}\" text-anchor=\"start\"><title>{3}</title>{2}</text>",
                n.X, n.Y, HttpUtility.HtmlEncode(n.Texto), HttpUtility.HtmlEncode(n.Completo));
        }
    }
    private static void Cartesiano(StringBuilder sb, GraficoAnalisis g, Func<string, string> t)
    {
        var todos = g.Puntos.Concat(g.Linea).Concat(g.BandaInferior).Concat(g.BandaSuperior).ToList();
        decimal minX = todos.Min(p => p.X), maxX = todos.Max(p => p.X);
        decimal minY = Math.Min(0, todos.Min(p => p.Y)), maxY = todos.Max(p => p.Y);
        if (maxX == minX) { maxX += 1; minX -= 1; }
        if (maxY == minY) maxY = minY + 1;
        decimal margenX = (maxX - minX) * 0.05m;
        minX -= margenX; maxX += margenX;
        maxY += (maxY - minY) * 0.08m;
        Func<decimal, double> px = x => IZQ + (double)((x - minX) / (maxX - minX)) * (ANCHO - IZQ - DER);
        Func<decimal, double> py = y => ARR + (1 - (double)((y - minY) / (maxY - minY))) * (ALTO - ARR - ABA);

        EjeY(sb, minY, maxY, py, t(g.ClaveEjeY));
        // Eje X: marcas enteras en la serie (semanas), 5 marcas en la dispersión
        sb.Append("<g class=\"calc-eje\">");
        IEnumerable<decimal> marcasX = g.Tipo == GraficoAnalisis.SERIE
            ? Enumerable.Range((int)Math.Ceiling(minX), (int)Math.Floor(maxX) - (int)Math.Ceiling(minX) + 1).Select(i => (decimal)i)
            : Marcas(minX, maxX);
        foreach (decimal x in marcasX)
        {
            sb.AppendFormat(CultureInfo.InvariantCulture, "<text x=\"{0:0.#}\" y=\"{1}\" text-anchor=\"middle\">{2}</text>", px(x), ALTO - ABA + 16, HttpUtility.HtmlEncode(Numero(x)));
        }
        sb.AppendFormat(CultureInfo.InvariantCulture, "<text class=\"calc-eje-titulo\" x=\"{0}\" y=\"{1}\" text-anchor=\"middle\">{2}</text>",
            (IZQ + ANCHO - DER) / 2, ALTO - 6, HttpUtility.HtmlEncode(t(g.ClaveEjeX)));
        sb.Append("</g>");

        // Banda de la proyección (±2 errores estándar)
        if (g.BandaSuperior.Count > 1)
        {
            var poligono = g.BandaSuperior.Select(p => Par(px(p.X), py(p.Y))).Concat(g.BandaInferior.AsEnumerable().Reverse().Select(p => Par(px(p.X), py(p.Y))));
            sb.Append("<polygon class=\"calc-banda\" points=\"").Append(string.Join(" ", poligono)).Append("\" />");
        }
        // Recta ajustada
        if (g.Linea.Count > 1)
        {
            sb.Append("<polyline class=\"calc-recta\" points=\"").Append(string.Join(" ", g.Linea.Select(p => Par(px(p.X), py(p.Y))))).Append("\" />");
        }
        // Serie real unida por una línea
        if (g.Tipo == GraficoAnalisis.SERIE)
        {
            sb.Append("<polyline class=\"calc-serie\" points=\"").Append(string.Join(" ", g.Puntos.Select(p => Par(px(p.X), py(p.Y))))).Append("\" />");
        }
        foreach (PuntoGrafico p in g.Puntos)
        {
            string color = Color(p.Clasificacion);
            sb.Append("<g class=\"calc-punto\" data-etiqueta=\"").Append(HttpUtility.HtmlAttributeEncode(p.Etiqueta ?? "")).Append("\">");
            sb.AppendFormat(CultureInfo.InvariantCulture, "<circle cx=\"{0:0.#}\" cy=\"{1:0.#}\" r=\"5.5\" fill=\"{2}\"><title>{3}: {4}</title></circle>",
                px(p.X), py(p.Y), color, HttpUtility.HtmlEncode(p.Etiqueta), HttpUtility.HtmlEncode(Numero(p.Y)));
            sb.Append("</g>");
        }
        if (g.Tipo == GraficoAnalisis.DISPERSION) NombresDePuntos(sb, g.Puntos, px, py);
    }
    #endregion

    #region Barras
    private static void Barras(StringBuilder sb, GraficoAnalisis g, Func<string, string> t)
    {
        int n = g.Puntos.Count;
        decimal minY = Math.Min(0, g.Puntos.Min(p => p.Y)), maxY = Math.Max(0, g.Puntos.Max(p => p.Y));
        if (maxY == minY) maxY = minY + 1;
        decimal rango = maxY - minY;
        maxY += rango * 0.08m;
        if (minY < 0) minY -= rango * 0.08m;
        Func<decimal, double> py = y => ARR + (1 - (double)((y - minY) / (maxY - minY))) * (ALTO - ARR - ABA);
        bool conAcumulada = g.Linea.Count > 1;
        int derecha = conAcumulada ? 46 : DER; // lugar para el eje del % acumulado
        double ancho = (double)(ANCHO - IZQ - derecha) / n;
        EjeY(sb, minY, maxY, py, t(g.ClaveEjeY));
        double cero = py(0);
        sb.AppendFormat(CultureInfo.InvariantCulture, "<line class=\"calc-cero\" x1=\"{0}\" x2=\"{1}\" y1=\"{2:0.#}\" y2=\"{2:0.#}\" />", IZQ, ANCHO - derecha, cero);
        for (int i = 0; i < n; i++)
        {
            PuntoGrafico p = g.Puntos[i];
            double x = IZQ + i * ancho + ancho * 0.15, w = ancho * 0.7, y = py(p.Y);
            double arriba = Math.Min(y, cero), alto = Math.Max(1, Math.Abs(cero - y));
            sb.Append("<g class=\"calc-punto\" data-etiqueta=\"").Append(HttpUtility.HtmlAttributeEncode(p.Etiqueta ?? "")).Append("\">");
            sb.AppendFormat(CultureInfo.InvariantCulture, "<rect x=\"{0:0.#}\" y=\"{1:0.#}\" width=\"{2:0.#}\" height=\"{3:0.#}\" rx=\"2\" fill=\"{4}\"><title>{5}: {6}</title></rect>",
                x, arriba, w, alto, Color(p.Clasificacion), HttpUtility.HtmlEncode(p.Etiqueta), HttpUtility.HtmlEncode(Numero(p.Y)));
            if (n <= 16)
            {
                sb.AppendFormat(CultureInfo.InvariantCulture, "<text class=\"calc-barra-nombre\" x=\"{0:0.#}\" y=\"{1}\" text-anchor=\"middle\">{2}</text>",
                    x + w / 2, ALTO - ABA + 16, HttpUtility.HtmlEncode(Recortar(p.Etiqueta, Math.Max(4, (int)(ancho / 7)))));
            }
            sb.Append("</g>");
        }
        // Curva acumulada (Pareto), en % sobre el mismo ancho
        if (conAcumulada)
        {
            Func<decimal, double> pyPorcentaje = v => ARR + (1 - (double)(v / 100m)) * (ALTO - ARR - ABA);
            // Eje derecho: 0 % a 100 % de la curva acumulada
            sb.Append("<g class=\"calc-eje calc-eje-porcentaje\">");
            foreach (int v in new[] { 0, 25, 50, 75, 100 })
                sb.AppendFormat(CultureInfo.InvariantCulture, "<text x=\"{0}\" y=\"{1:0.#}\" text-anchor=\"start\">{2} %</text>", ANCHO - derecha + 6, pyPorcentaje(v) + 4, v);
            sb.Append("</g>");
            var puntos = g.Linea.Select((p, i) => Par(IZQ + i * ancho + ancho / 2, pyPorcentaje(p.Y)));
            sb.Append("<polyline class=\"calc-acumulada\" points=\"").Append(string.Join(" ", puntos)).Append("\" />");
        }
    }
    #endregion

    #region Auxiliares
    private static void EjeY(StringBuilder sb, decimal pMin, decimal pMax, Func<decimal, double> py, string pTitulo)
    {
        sb.Append("<g class=\"calc-eje\">");
        foreach (decimal y in Marcas(pMin, pMax))
        {
            sb.AppendFormat(CultureInfo.InvariantCulture, "<line class=\"calc-guia\" x1=\"{0}\" x2=\"{1}\" y1=\"{2:0.#}\" y2=\"{2:0.#}\" />", IZQ, ANCHO - DER, py(y));
            sb.AppendFormat(CultureInfo.InvariantCulture, "<text x=\"{0}\" y=\"{1:0.#}\" text-anchor=\"end\">{2}</text>", IZQ - 8, py(y) + 4, HttpUtility.HtmlEncode(Numero(y)));
        }
        sb.AppendFormat(CultureInfo.InvariantCulture, "<text class=\"calc-eje-titulo\" transform=\"rotate(-90)\" x=\"{0}\" y=\"14\" text-anchor=\"middle\">{1}</text>",
            -(ARR + ALTO - ABA) / 2, HttpUtility.HtmlEncode(pTitulo));
        sb.Append("</g>");
    }
    // Unas 5 marcas "redondas" (1, 2, 2,5 o 5 por potencia de 10) entre el mínimo y el máximo
    private static IEnumerable<decimal> Marcas(decimal pMin, decimal pMax)
    {
        double rango = (double)(pMax - pMin);
        if (rango <= 0) return new[] { pMin };
        double paso = Math.Pow(10, Math.Floor(Math.Log10(rango / 5)));
        foreach (double factor in new[] { 1, 2, 2.5, 5, 10 })
        {
            if (rango / (paso * factor) <= 6) { paso *= factor; break; }
        }
        decimal p = (decimal)paso;
        decimal inicio = Math.Ceiling(pMin / p) * p;
        var marcas = new List<decimal>();
        for (decimal v = inicio; v <= pMax && marcas.Count < 12; v += p) marcas.Add(v);
        return marcas;
    }
    private static string Numero(decimal pValor)
    {
        decimal absoluto = Math.Abs(pValor);
        if (absoluto >= 1000000) return (pValor / 1000000).ToString("0.#", CultureInfo.CurrentCulture) + "M";
        if (absoluto >= 10000) return (pValor / 1000).ToString("0.#", CultureInfo.CurrentCulture) + "k";
        return pValor.ToString(absoluto >= 100 ? "#,##0" : "0.##", CultureInfo.CurrentCulture);
    }
    private static string Par(double x, double y)
    {
        return x.ToString("0.#", CultureInfo.InvariantCulture) + "," + y.ToString("0.#", CultureInfo.InvariantCulture);
    }
    private static string Color(string pClasificacion)
    {
        string color;
        return pClasificacion != null && COLORES.TryGetValue(pClasificacion, out color) ? color : COLORES["normal"];
    }
    private static string Recortar(string pTexto, int pMaximo)
    {
        pTexto = pTexto ?? "";
        return pTexto.Length <= pMaximo ? pTexto : pTexto.Substring(0, pMaximo - 1) + "…";
    }
    #endregion
}
