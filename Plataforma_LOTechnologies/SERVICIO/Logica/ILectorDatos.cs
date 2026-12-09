using System;
using System.Collections.Generic;

namespace SERVICIO.Logica
{
    #region Strategy — Estrategia
    public interface ILectorDatos
    {
        // Extensión que lee esta estrategia, en minúsculas y con punto (".csv")
        string Extension { get; }

        // pTipo: TIPO_VENTA o TIPO_STOCK (el lector XML lo usa para validar contra su XSD).
        List<string[]> Leer(byte[] pContenido, string pTipo);
    }
    #endregion
}
