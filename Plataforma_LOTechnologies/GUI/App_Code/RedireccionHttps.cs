using System;
using System.Configuration;
using System.Web;

/// <summary>
/// HTTPS en la comunicación cliente-servidor.
/// Si llega un pedido por http, lo redirige a la misma dirección con https, así los datos que viajan entre
/// el navegador y el servidor (contraseñas, datos del negocio, cookie de sesión) van siempre cifrados.
/// HTTPS combina cifrado asimétrico (el certificado, para acordar una clave) y simétrico (AES, para los datos).
/// Se llama desde Global.asax en cada pedido, así cubre también las páginas que no heredan de PaginaBase
/// (inicio de sesión, recuperar contraseña, landing).
/// Web.config: ForzarHttps = "true" para activarlo y PuertoHttps = puerto del sitio https (443 en IIS; 443xx en IIS Express).
/// </summary>
public static class RedireccionHttps
{
    private const int PUERTO_HTTPS_PREDETERMINADO = 443;

    public static bool Activa
    {
        get { return string.Equals(ConfigurationManager.AppSettings["ForzarHttps"], "true", StringComparison.OrdinalIgnoreCase); }
    }
    private static int PuertoHttps
    {
        get
        {
            int puerto;
            return int.TryParse(ConfigurationManager.AppSettings["PuertoHttps"], out puerto) && puerto > 0 ? puerto : PUERTO_HTTPS_PREDETERMINADO;
        }
    }
    public static void Aplicar(HttpContext pContexto)
    {
        if (!Activa || pContexto.Request.IsSecureConnection) return;
        int puerto = PuertoHttps;
        var destino = new UriBuilder(pContexto.Request.Url)
        {
            Scheme = Uri.UriSchemeHttps,
            Port = puerto == PUERTO_HTTPS_PREDETERMINADO ? -1 : puerto
        };
        // 302 (temporal) para que el navegador no la recuerde si después se apaga ForzarHttps
        pContexto.Response.Redirect(destino.Uri.AbsoluteUri, false);
        pContexto.ApplicationInstance.CompleteRequest();
    }
}
