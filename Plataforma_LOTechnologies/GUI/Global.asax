<%@ Application Language="C#" %>

<script runat="server">
    // Se ejecuta una vez, cuando arranca la aplicación
    void Application_Start(object sender, EventArgs e)
    {
        // La DAL cifra los datos sensibles con el AES de SERVICIO.Logica.Encriptado (ver DAL/CifradoCampos.cs)
        DAL.CifradoCampos.Configurar(SERVICIO.Logica.Encriptado.Instancia);
        // Cifra los datos que todavía estén en texto normal y amplía las columnas si hace falta (ver SERVICIO/Logica/MigracionCifrado.cs)
        try
        {
            new SERVICIO.Logica.MigracionCifrado().CifrarDatosPendientes();
        }
        catch (Exception error)
        {
            try
            {
                string detalle = error.Message.Length > 180 ? error.Message.Substring(0, 180) : error.Message;
                SERVICIO.Logica.SucesoServicio.Instancia.RegistrarSuceso("Sistema", "Error en el cifrado de datos al iniciar — " + detalle, "Seguridad", 3);
            }
            catch (Exception)
            {
                // Sin base disponible no hay dónde registrarlo
            }
            throw; // se muestra en la primera página, así no pasa desapercibido
        }
    }

    // Se ejecuta al principio de cada pedido al sitio: si llegó por http, se redirige a https (ver App_Code/RedireccionHttps.cs)
    void Application_BeginRequest(object sender, EventArgs e)
    {
        RedireccionHttps.Aplicar(HttpContext.Current);
    }
</script>
