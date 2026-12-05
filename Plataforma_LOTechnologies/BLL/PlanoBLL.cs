using System;
using System.Collections.Generic;
using System.Linq;
using BE;
using DAL;
using SERVICIO.Logica;

namespace BLL
{
    // Plano dibujado del local: guardarlo, validarlo y aplicar a los sectores lo que se calcula de él
    public class PlanoBLL
    {
        private PlanoDAL planoDAL = new PlanoDAL();
        private LayoutDAL layoutDAL = new LayoutDAL();
        private SectorDAL sectorDAL = new SectorDAL();
        private LocalDAL localDAL = new LocalDAL();
        private DigitoVerificador digitos = new DigitoVerificador();
        public const decimal METROS_CELDA_PREDETERMINADOS = 4m;

        public PlanoLocal ObtenerPlano(int pCodigoLayout)
        {
            ControlAcceso.Validar(EntidadEmpresa.Layout, pCodigoLayout);
            return planoDAL.ObtenerPlano(pCodigoLayout);
        }
        // Plano del layout vigente del local (null si no hay layout vigente o no tiene plano dibujado)
        public PlanoLocal ObtenerPlanoVigente(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            LayoutBE vigente = layoutDAL.ObtenerLayoutVigente(pCodigoLocal);
            return vigente == null ? null : planoDAL.ObtenerPlano(vigente.CodigoLayout);
        }
        public HashSet<int> ObtenerLayoutsConPlano(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            return planoDAL.ObtenerLayoutsConPlano(pCodigoLocal);
        }
        public Dictionary<int, MetricaSectorPlano> CalcularMetricas(PlanoLocal pPlano)
        {
            return GeometriaPlano.CalcularMetricas(pPlano);
        }

        #region Validación
        // Errores que impiden guardar el plano
        public List<ExcepcionTraducible> Validar(PlanoLocal pPlano, List<SectorListado> pSectoresDelLocal)
        {
            var errores = new List<ExcepcionTraducible>();
            if (!pPlano.Celdas.Any(c => c.Tipo == CeldaPlano.TIPO_ENTRADA)) errores.Add(new ExcepcionTraducible("plano.errSinEntrada"));
            Dictionary<int, string> nombres = pSectoresDelLocal.ToDictionary(s => s.CodigoSector, s => s.Nombre);
            if (pPlano.Celdas.Any(c => c.Tipo == CeldaPlano.TIPO_SECTOR && (c.CodigoSector == null || !nombres.ContainsKey(c.CodigoSector.Value))))
            {
                errores.Add(new ExcepcionTraducible("plano.errSectorInvalido"));
                return errores;
            }
            List<string> sinAcceso = GeometriaPlano.CalcularMetricas(pPlano).Values.Where(m => m.PasosDesdeEntrada == null)
                                                   .Select(m => nombres[m.CodigoSector]).OrderBy(n => n).ToList();
            if (sinAcceso.Count > 0) errores.Add(new ExcepcionTraducible("plano.errSinAcceso", string.Join(", ", sinAcceso)));
            return errores;
        }
        // Avisos que no impiden guardar: sectores activos del local que no están dibujados
        public List<string> SectoresSinDibujar(PlanoLocal pPlano, List<SectorListado> pSectoresDelLocal)
        {
            HashSet<int> dibujados = new HashSet<int>(pPlano.Celdas.Where(c => c.CodigoSector != null).Select(c => c.CodigoSector.Value));
            return pSectoresDelLocal.Where(s => s.Estado && !dibujados.Contains(s.CodigoSector)).Select(s => s.Nombre).ToList();
        }
        #endregion

        #region Guardar
        // Crea el layout (si CodigoLayout = 0) o lo modifica, y guarda su plano. Devuelve el código del layout.
        public int GuardarLayoutConPlano(LayoutBE pLayout, PlanoLocal pPlano)
        {
            if (pLayout.CodigoLayout == 0) ControlAcceso.Validar(EntidadEmpresa.Local, pLayout.CodigoLocal);
            else
            {
                ControlAcceso.Validar(EntidadEmpresa.Layout, pLayout.CodigoLayout);
                LayoutBE existente = layoutDAL.ObtenerLayoutPorCodigo(pLayout.CodigoLayout);
                if (existente == null || existente.CodigoLocal != pLayout.CodigoLocal) throw new ExcepcionTraducible("comun.datosInvalidos");
            }
            pLayout.Nombre = (pLayout.Nombre ?? "").Trim();
            pLayout.Descripcion = (pLayout.Descripcion ?? "").Trim();
            if (pLayout.Nombre == "" || pLayout.Nombre.Length > 50 || pLayout.Descripcion == "") throw new ExcepcionTraducible("comun.completeDatos");
            if (pPlano == null) throw new ExcepcionTraducible("plano.errFormato");
            List<ExcepcionTraducible> errores = Validar(pPlano, sectorDAL.ObtenerSectoresPorLocal(pLayout.CodigoLocal));
            if (errores.Count > 0) throw errores[0];

            int codigoLayout;
            if (pLayout.CodigoLayout == 0)
            {
                pLayout.NombreArchivo = "";
                pLayout.TamanioArchivo = "";
                codigoLayout = layoutDAL.AgregarLayout(pLayout);
            }
            else
            {
                codigoLayout = pLayout.CodigoLayout;
                layoutDAL.ModificarLayout(pLayout);
            }
            pPlano.CodigoLayout = codigoLayout;
            List<int> celdas = planoDAL.GuardarPlano(pPlano);

            bool esVigente = pLayout.Estado == LayoutBLL.ESTADO_VIGENTE;
            List<int> layouts = esVigente ? layoutDAL.DesactivarOtros(pLayout.CodigoLocal, codigoLayout) : new List<int>();
            layouts.Add(codigoLayout);
            digitos.ActualizarDigitoFilas("Layout", layouts.Cast<object>());
            digitos.ActualizarDigitoFilas("LayoutGrilla", new object[] { codigoLayout });
            if (celdas.Count > 0) digitos.ActualizarDigitoFilas("LayoutCelda", celdas.Cast<object>());
            else digitos.ActualizarDigitoVertical("LayoutCelda");
            if (esVigente) AplicarASectores(pPlano);
            Usuario usuario = Sesion.Instancia.Usuario;
            SucesoServicio.Instancia.RegistrarSuceso($"{usuario.Nombre} {usuario.Apellido}", "Dibujar plano del local", "Gestión locales", 2);
            return codigoLayout;
        }
        // La superficie y la ubicación de cada sector dibujado pasan a ser las del plano vigente
        public void AplicarASectores(PlanoLocal pPlano)
        {
            Dictionary<int, MetricaSectorPlano> metricas = GeometriaPlano.CalcularMetricas(pPlano);
            if (metricas.Count == 0) return;
            foreach (MetricaSectorPlano metrica in metricas.Values)
            {
                sectorDAL.ActualizarDatosDelPlano(metrica.CodigoSector, metrica.Superficie, metrica.Ubicacion);
            }
            digitos.ActualizarDigitoFilas("Sector", metricas.Keys.Cast<object>());
        }
        // Borra el plano de un layout (se usa al eliminar el layout)
        public void EliminarPlano(int pCodigoLayout)
        {
            if (planoDAL.EliminarPlano(pCodigoLayout))
            {
                digitos.ActualizarDigitoVertical("LayoutGrilla");
                digitos.ActualizarDigitoVertical("LayoutCelda");
            }
        }
        #endregion

        #region Plano inicial del editor
        // Punto de partida para un plano nuevo: copia del plano vigente si existe; si no, una propuesta armada
        // con la ubicación (zona de 3 x 3) que ya tienen los sectores
        public PlanoLocal CrearPlanoInicial(int pCodigoLocal)
        {
            PlanoLocal vigente = ObtenerPlanoVigente(pCodigoLocal);
            if (vigente != null)
            {
                vigente.CodigoLayout = 0;
                return vigente;
            }
            return CrearPlanoSugerido(pCodigoLocal);
        }
        // Propuesta de 12 x 8 con la ubicación (zona de 3 x 3) que ya tienen los sectores (ver GeometriaPlano.ArmarPlanoSugerido)
        public PlanoLocal CrearPlanoSugerido(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            int columnas = PlanoLocal.COLUMNAS_PREDETERMINADAS, filas = PlanoLocal.FILAS_PREDETERMINADAS;
            LocalBE local = localDAL.ObtenerLocalPorCodigo(pCodigoLocal);
            decimal metros = METROS_CELDA_PREDETERMINADOS;
            if (local?.SuperficieAprox != null && local.SuperficieAprox > 0)
            {
                metros = Math.Round(local.SuperficieAprox.Value / (columnas * filas) * 2, MidpointRounding.AwayFromZero) / 2; // múltiplo de 0,5
                metros = Math.Max(PlanoLocal.MINIMO_METROS_CELDA, Math.Min(PlanoLocal.MAXIMO_METROS_CELDA, metros));
            }
            List<SectorListado> sectores = sectorDAL.ObtenerSectoresPorLocal(pCodigoLocal).Where(s => s.Estado).ToList();
            return GeometriaPlano.ArmarPlanoSugerido(metros, sectores.Select(s => new KeyValuePair<int, string>(s.CodigoSector, s.Ubicacion)).ToList());
        }
        #endregion
    }
}
