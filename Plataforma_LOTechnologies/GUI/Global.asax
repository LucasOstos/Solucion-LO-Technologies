<%@ Application Language="C#" %>

<script runat="server">
    // Se ejecuta al principio de cada pedido al sitio: si llegó por http, se redirige a https (ver App_Code/RedireccionHttps.cs)
    void Application_BeginRequest(object sender, EventArgs e)
    {
        RedireccionHttps.Aplicar(HttpContext.Current);
    }
</script>
