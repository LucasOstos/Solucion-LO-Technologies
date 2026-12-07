using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    public class SectorBLL
    {
        private SectorDAL sectorDAL = new SectorDAL();
        private DigitoVerificador digitos = new DigitoVerificador();
        public List<SectorListado> ObtenerSectoresPorLocal(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            return sectorDAL.ObtenerSectoresPorLocal(pCodigoLocal);
        }
        public SectorBE ObtenerSectorPorCodigo(int pCodigoSector)
        {
            ControlAcceso.Validar(EntidadEmpresa.Sector, pCodigoSector);
            return sectorDAL.ObtenerSectorPorCodigo(pCodigoSector);
        }
        public void CrearSector(SectorBE pSector)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pSector.CodigoLocal);
            int codigoSectorNuevo = sectorDAL.AgregarSector(pSector);
            digitos.ActualizarDigitoFila("Sector", codigoSectorNuevo);
            RecalcularCirculacionSiHayConteos(pSector.CodigoLocal);
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}", "ABM de sectores del local", "Gestión locales", 2);
        }
        // Si el local recibe conteos de personas, la circulación escrita a mano se reemplaza por la calculada
        private void RecalcularCirculacionSiHayConteos(int pCodigoLocal)
        {
            if (new IntegracionDAL().TieneConteos(pCodigoLocal)) new CirculacionBLL().Recalcular(pCodigoLocal);
        }
        public void ModificarSector(SectorBE pSector)
        {
            ControlAcceso.Validar(EntidadEmpresa.Sector, pSector.CodigoSector);
            // Si el sector está dibujado en el plano vigente, su superficie y su ubicación son las del plano
            PlanoLocal plano = new PlanoBLL().ObtenerPlanoVigente(pSector.CodigoLocal);
            MetricaSectorPlano metrica;
            if (plano != null && GeometriaPlano.CalcularMetricas(plano).TryGetValue(pSector.CodigoSector, out metrica))
            {
                pSector.Superficie = metrica.Superficie;
                pSector.Ubicacion = metrica.Ubicacion;
            }
            sectorDAL.ModificarSector(pSector);
            digitos.ActualizarDigitoFila("Sector", pSector.CodigoSector);
            RecalcularCirculacionSiHayConteos(pSector.CodigoLocal);
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}", "ABM de sectores del local", "Gestión locales", 2);
        }
    }
}
