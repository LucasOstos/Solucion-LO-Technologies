using System;
using System.Collections.Generic;

namespace BE
{
    // Personas contadas por un sensor en una hora: el de la entrada del local (CodigoSector null) o el de un sector
    public class ConteoBE
    {
        public int CodigoConteo { get; set; }
        public int CodigoLocal { get; set; }
        public int? CodigoSector { get; set; }
        public DateTime FechaHora { get; set; }
        public int Personas { get; set; }
    }

    // Respuesta del web service IntegracionWS a cada envío del sistema de punto de venta
    public class RespuestaIntegracion
    {
        public const string ESTADO_ACEPTADO = "Aceptado";
        public const string ESTADO_PARCIAL = "Parcial";     // se guardaron las filas correctas y se rechazaron las demás
        public const string ESTADO_RECHAZADO = "Rechazado"; // no se guardó nada
        public int Lote { get; set; }        // número de importación (0 si se rechazó todo)
        public string Estado { get; set; }
        public int Aceptados { get; set; }
        public int Rechazados { get; set; }
        public List<ErrorIntegracion> Errores { get; set; } = new List<ErrorIntegracion>();
    }
    // Error de una fila. La clave es la misma de las traducciones del sistema (por ejemplo importar.errProductoNoExiste),
    // así quien llama puede mostrarla en su idioma; Fila 0 = error del envío completo.
    public class ErrorIntegracion
    {
        public int Fila { get; set; }
        public string Clave { get; set; }
        public List<string> Parametros { get; set; } = new List<string>();
    }

    public class EstadoClaveIntegracion
    {
        public bool Generada { get; set; }
        public DateTime? FechaGeneracion { get; set; }
    }

    // Opciones del sistema de punto de venta simulado
    public class OpcionesSimulacion
    {
        public const int MAXIMO_DIAS = 31;
        public int CodigoLocal { get; set; }
        public DateTime Desde { get; set; }
        public DateTime Hasta { get; set; }
        public int TicketsPorDia { get; set; }
        public bool EnviarVentas { get; set; }
        public bool EnviarStock { get; set; }
        public bool EnviarConteos { get; set; }
        // Modo "en vivo": genera solo un tramo de 10 minutos que termina en este momento (en lugar del período completo)
        public DateTime? TramoEnVivo { get; set; }
        public int? Semilla { get; set; }
    }
    // Lo que generó el simulador: el XML de cada tipo (null si no se pidió) y cuántos registros tiene
    public class SimulacionPos
    {
        public int CodigoLocal { get; set; }
        public int Tickets { get; set; }
        public string XmlVentas { get; set; }
        public int RegistrosVentas { get; set; }
        public string XmlStock { get; set; }
        public int RegistrosStock { get; set; }
        public string XmlConteos { get; set; }
        public int RegistrosConteos { get; set; }
    }
    // Datos del local que usa el simulador
    public class ProductoSimulacion
    {
        public int CodigoProducto { get; set; }
        public int NumeroSerie { get; set; }
        public decimal Precio { get; set; }
        public int? CodigoSector { get; set; }
        public int VendidoHistorico { get; set; } // unidades de los últimos 90 días: da la popularidad
        public int? StockActual { get; set; }
        public int? Minimo { get; set; }
        public int? Maximo { get; set; }
    }
}
