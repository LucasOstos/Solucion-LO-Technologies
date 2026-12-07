using System;
using System.Collections.Generic;
using System.Linq;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    /// <summary>
    /// Circulación de cada sector calculada con los conteos de personas que llegan por la integración:
    ///     circulación = personas que pasaron por el sector ÷ personas que entraron al local × 100
    /// sobre los últimos DIAS_CALCULO días con conteos. Mientras el local no tenga conteos, la circulación se carga a mano.
    /// </summary>
    public class CirculacionBLL
    {
        public const int DIAS_CALCULO = 30;
        private IntegracionDAL integracionDAL = new IntegracionDAL();
        private SectorDAL sectorDAL = new SectorDAL();
        private DigitoVerificador digitos = new DigitoVerificador();

        public bool TieneConteos(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            return integracionDAL.TieneConteos(pCodigoLocal);
        }

        // Circulación calculada de cada sector (vacío si el local no tiene conteos de la entrada)
        public Dictionary<int, decimal> Calcular(int pCodigoLocal)
        {
            long entrada;
            Dictionary<int, long> porSector = integracionDAL.ObtenerPersonasPorSector(pCodigoLocal, DIAS_CALCULO, out entrada);
            var resultado = new Dictionary<int, decimal>();
            if (entrada <= 0) return resultado;
            foreach (SectorListado sector in sectorDAL.ObtenerSectoresPorLocal(pCodigoLocal).Where(s => s.Estado))
            {
                long personas;
                porSector.TryGetValue(sector.CodigoSector, out personas);
                resultado[sector.CodigoSector] = Math.Round(Math.Min(100m, personas * 100m / entrada), 1);
            }
            return resultado;
        }

        // Guarda la circulación calculada en cada sector activo. No usa la sesión: se llama también desde la integración.
        public void Recalcular(int pCodigoLocal)
        {
            Dictionary<int, decimal> calculada = Calcular(pCodigoLocal);
            if (calculada.Count == 0) return;
            var actuales = sectorDAL.ObtenerSectoresPorLocal(pCodigoLocal).ToDictionary(s => s.CodigoSector, s => s.Circulacion);
            var modificados = new List<object>();
            foreach (var valor in calculada)
            {
                decimal? actual;
                actuales.TryGetValue(valor.Key, out actual);
                if (actual == valor.Value) continue;
                sectorDAL.ActualizarCirculacion(valor.Key, valor.Value);
                modificados.Add(valor.Key);
            }
            if (modificados.Count > 0) digitos.ActualizarDigitoFilas("Sector", modificados);
        }
    }
}
