using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web;
using BE;

public static class PanelCalculo
{
    // Botón que abre el panel; pResaltar = código del sector o producto que se marca en la tabla y en el gráfico
    public static string Boton(string pCodigo, string pTexto, int? pResaltar = null)
    {
        var sb = new StringBuilder("<button type=\"button\" class=\"calc-boton\" data-calculo=\"");
        sb.Append(HttpUtility.HtmlAttributeEncode(pCodigo)).Append('"');
        if (pResaltar != null) sb.Append(" data-resaltar=\"").Append(pResaltar.Value).Append('"');
        sb.Append(" aria-haspopup=\"dialog\">").Append("&#8721; ").Append(HttpUtility.HtmlEncode(pTexto)).Append("</button>");
        return sb.ToString();
    }

    public static string Generar(ResultadoAnalisis pResultado, Func<string, object[], string> pTraducir)
    {
        if (pResultado == null) return "";
        Func<string, string> t = c => pTraducir(c, new object[0]);
        string id = "calculo-" + pResultado.Codigo;
        string titulo = t(pResultado.ClaveTitulo);
        var sb = new StringBuilder();
        sb.Append("<div class=\"calc-fondo\" id=\"").Append(id).Append("\" hidden=\"hidden\">");
        sb.Append("<div class=\"calc-caja\" role=\"dialog\" aria-modal=\"true\" aria-labelledby=\"").Append(id).Append("-titulo\" tabindex=\"-1\">");
        sb.Append("<div class=\"calc-encabezado\"><h3 id=\"").Append(id).Append("-titulo\">").Append(HttpUtility.HtmlEncode(titulo)).Append("</h3>")
          .Append("<button type=\"button\" class=\"calc-cerrar\" aria-label=\"").Append(HttpUtility.HtmlAttributeEncode(t("calculo.cerrar"))).Append("\">&times;</button></div>");
        sb.Append("<p class=\"calc-explicacion\">").Append(HttpUtility.HtmlEncode(t(pResultado.ClaveExplicacion))).Append("</p>");

        if (!pResultado.DatosSuficientes)
        {
            sb.Append("<p class=\"mensaje calc-insuficiente\" role=\"status\">")
              .Append(HttpUtility.HtmlEncode(pTraducir(pResultado.ClaveDatosInsuficientes, pResultado.ParametrosInsuficientes ?? new object[0]))).Append("</p>");
            sb.Append("</div></div>");
            return sb.ToString();
        }

        if (pResultado.Grafico != null && (pResultado.Grafico.Puntos.Count > 0 || pResultado.Grafico.Linea.Count > 0))
            sb.Append("<div class=\"calc-grafico\">").Append(GraficoSvg.Generar(pResultado.Grafico, t, titulo)).Append(Leyenda(pResultado, t)).Append("</div>");

        sb.Append("<h4>").Append(HttpUtility.HtmlEncode(t("calculo.pasoAPaso"))).Append("</h4><ol class=\"calc-pasos\">");
        foreach (PasoCalculo paso in pResultado.Pasos)
        {
            string sustitucion = Sustituir(paso);
            sb.Append("<li><span class=\"calc-paso-texto\">").Append(HttpUtility.HtmlEncode(t(paso.ClaveDescripcion))).Append("</span>")
              .Append("<code class=\"calc-formula\">").Append(HttpUtility.HtmlEncode(paso.Formula)).Append("</code>");
            if (sustitucion != paso.Formula) // sin números para reemplazar no se repite la fórmula
                sb.Append("<code class=\"calc-sustitucion\">").Append(HttpUtility.HtmlEncode(sustitucion)).Append("</code>");
            sb.Append("</li>");
        }
        sb.Append("</ol>");

        if (pResultado.Filas.Count > 0 && pResultado.Grafico != null)
        {
            sb.Append("<h4>").Append(HttpUtility.HtmlEncode(t("calculo.datos"))).Append("</h4><div class=\"calc-tabla-contenedor\"><table class=\"tabla calc-tabla\"><thead><tr><th></th>");
            foreach (string clave in pResultado.Grafico.ClavesColumnas) sb.Append("<th>").Append(HttpUtility.HtmlEncode(t(clave))).Append("</th>");
            sb.Append("</tr></thead><tbody>");
            foreach (FilaAnalisis fila in pResultado.Filas)
            {
                sb.Append("<tr data-codigo=\"").Append(fila.Codigo).Append("\" class=\"calc-fila-").Append(HttpUtility.HtmlAttributeEncode(fila.Clasificacion ?? "normal")).Append("\">");
                sb.Append("<th scope=\"row\">").Append(HttpUtility.HtmlEncode(fila.Etiqueta)).Append(Marca(fila.Clasificacion, t)).Append("</th>");
                foreach (decimal? valor in fila.Valores) sb.Append("<td>").Append(valor == null ? "-" : HttpUtility.HtmlEncode(Formatear(valor.Value))).Append("</td>");
                sb.Append("</tr>");
            }
            sb.Append("</tbody></table></div>");
        }
        sb.Append("</div></div>");
        return sb.ToString();
    }

    // La fórmula con los números del local, en el formato del idioma
    private static string Sustituir(PasoCalculo pPaso)
    {
        // Los negativos van entre paréntesis para que "a − (−2,5)" se lea bien
        object[] numeros = (pPaso.Numeros ?? new decimal[0]).Select(n => (object)(n < 0 ? "(" + Formatear(n) + ")" : Formatear(n))).ToArray();
        try { return string.Format(CultureInfo.CurrentCulture, pPaso.Sustitucion ?? "", numeros); }
        catch (FormatException) { return pPaso.Sustitucion; }
    }
    // Índice global (puntaje z) con signo y dos decimales: +0,83 / −0,41
    public static string FormatearIndice(decimal pIndice)
    {
        return pIndice.ToString("+0.00;−0.00;0.00", CultureInfo.CurrentCulture);
    }
    public static string Formatear(decimal pValor)
    {
        decimal absoluto = Math.Abs(pValor);
        string formato = absoluto >= 100 ? "#,##0.#" : absoluto >= 1 ? "#,##0.##" : "0.###";
        return pValor.ToString(formato, CultureInfo.CurrentCulture);
    }
    // Texto además del color: "▲ por encima", "▼ por debajo", "proyección", "A/B/C"
    private static string Marca(string pClasificacion, Func<string, string> t)
    {
        switch (pClasificacion)
        {
            case "sube": return " <span class=\"calc-marca calc-marca-arriba\">&#9650; " + HttpUtility.HtmlEncode(t("calculo.sube")) + "</span>";
            case "baja": return " <span class=\"calc-marca calc-marca-abajo\">&#9660; " + HttpUtility.HtmlEncode(t("calculo.baja")) + "</span>";
            case "arriba": return " <span class=\"calc-marca calc-marca-arriba\">&#9650; " + HttpUtility.HtmlEncode(t("calculo.porEncima")) + "</span>";
            case "abajo": return " <span class=\"calc-marca calc-marca-abajo\">&#9660; " + HttpUtility.HtmlEncode(t("calculo.porDebajo")) + "</span>";
            case "proyeccion": return " <span class=\"calc-marca\">" + HttpUtility.HtmlEncode(t("calculo.proyeccion")) + "</span>";
            case "A":
            case "B":
            case "C": return " <span class=\"calc-marca calc-marca-" + pClasificacion + "\">" + pClasificacion + "</span>";
            default: return "";
        }
    }
    private static string Leyenda(ResultadoAnalisis pResultado, Func<string, string> t)
    {
        var items = new List<string>();
        switch (pResultado.Codigo)
        {
            case ResultadoAnalisis.REGRESION:
            case ResultadoAnalisis.INDICE:
                items.Add(Item("#1f9d55", t("calculo.porEncima")));
                items.Add(Item("#2f6bff", t("calculo.dentroDeLoEsperado")));
                items.Add(Item("#d64545", t("calculo.porDebajo")));
                if (pResultado.Codigo == ResultadoAnalisis.REGRESION) items.Add(Item("#334155", t("calculo.rectaAjustada"), true));
                break;
            case ResultadoAnalisis.TENDENCIA:
                items.Add(Item("#2f6bff", t("calculo.ventasReales")));
                items.Add(Item("#334155", t("calculo.rectaAjustada"), true));
                items.Add(Item("#c7d8ff", t("calculo.bandaProyeccion")));
                break;
        }
        if (pResultado.Codigo != null && pResultado.Codigo.StartsWith("proyeccion") && pResultado.Grafico != null && pResultado.Grafico.Puntos.Count > 0)
        {
            items.Add(Item("#2f6bff", t("calculo.sectoresHoy")));
            if (pResultado.Grafico.Linea.Count > 0)
            {
                items.Add(Item("#94a3b8", t("calculo.conElEscenario")));
                items.Add(Item("#334155", t("calculo.rectaAjustada"), true));
            }
        }
        if (pResultado.Codigo == ResultadoAnalisis.PARETO)
        {
            items.Add(Item("#1f9d55", "A"));
            items.Add(Item("#d69e2e", "B"));
            items.Add(Item("#94a3b8", "C"));
            items.Add(Item("#b45309", t("calculo.curvaAcumulada"), true));
        }
        if (items.Count == 0) return "";
        return "<ul class=\"calc-leyenda\">" + string.Concat(items) + "</ul>";
    }
    private static string Item(string pColor, string pTexto, bool pLinea = false)
    {
        return "<li><span class=\"calc-leyenda-muestra" + (pLinea ? " calc-leyenda-linea" : "") + "\" style=\"background-color:" + pColor + "\"></span>"
             + HttpUtility.HtmlEncode(pTexto) + "</li>";
    }
}
