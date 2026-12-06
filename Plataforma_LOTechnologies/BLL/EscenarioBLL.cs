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
    public class EscenarioBLL
    {
        private EscenarioDAL escenarioDAL = new EscenarioDAL();
        private LayoutDAL layoutDAL = new LayoutDAL();
        private PlanoDAL planoDAL = new PlanoDAL();
        private SectorDAL sectorDAL = new SectorDAL();
        private DigitoVerificador digitos = new DigitoVerificador();
        public List<EscenarioListado> ObtenerEscenariosPorLocal(int pCodigoLocal)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pCodigoLocal);
            return escenarioDAL.ObtenerEscenariosPorLocal(pCodigoLocal);
        }
        public EscenarioBE ObtenerEscenarioPorCodigo(int pCodigoEscenario)
        {
            ControlAcceso.Validar(EntidadEmpresa.Escenario, pCodigoEscenario);
            return escenarioDAL.ObtenerEscenarioPorCodigo(pCodigoEscenario);
        }
        public List<EscenarioCambio> ObtenerCambiosPorEscenario(int pCodigoEscenario)
        {
            ControlAcceso.Validar(EntidadEmpresa.Escenario, pCodigoEscenario);
            return escenarioDAL.ObtenerCambiosPorEscenario(pCodigoEscenario);
        }
        public int CrearEscenario(EscenarioBE pEscenario, List<EscenarioCambio> pCambios)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pEscenario.CodigoLocal);
            pEscenario.Nombre = (pEscenario.Nombre ?? "").Trim();
            if (pEscenario.Nombre == "" || pEscenario.Nombre.Length > 100) throw new ExcepcionTraducible("comun.datosInvalidos");
            if (pCambios == null || pCambios.Count == 0) throw new ExcepcionTraducible("escenarios.errSinCambios");
            if (escenarioDAL.ExisteNombre(pEscenario.CodigoLocal, pEscenario.Nombre)) throw new ExcepcionTraducible("escenarios.errNombreRepetido");
            pEscenario.Estado = EscenarioBE.ESTADO_BORRADOR;
            if (pEscenario.CodigoLayout == null)
            {
                LayoutBE vigente = layoutDAL.ObtenerLayoutVigente(pEscenario.CodigoLocal);
                pEscenario.CodigoLayout = vigente?.CodigoLayout;
            }
            int codigoNuevo = escenarioDAL.AgregarEscenarioConCambios(pEscenario, pCambios);
            digitos.ActualizarDigitoFila("Escenario", codigoNuevo);
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}", "Crear escenario de simulación", "Gestión simulación", 2);
            return codigoNuevo;
        }
        // Escenario dibujado: se parte de una copia del plano vigente y se repinta. Los cambios se calculan comparando los dos planos.
        // pReubicarDestacados: sectores con "Reubicar productos destacados", el único cambio que no se dibuja en el plano
        public int CrearEscenarioConPlano(EscenarioBE pEscenario, PlanoLocal pPlanoPropuesto, List<int> pReubicarDestacados)
        {
            ControlAcceso.Validar(EntidadEmpresa.Local, pEscenario.CodigoLocal);
            pEscenario.Nombre = (pEscenario.Nombre ?? "").Trim();
            if (pEscenario.Nombre == "" || pEscenario.Nombre.Length > 100) throw new ExcepcionTraducible("comun.datosInvalidos");
            if (escenarioDAL.ExisteNombre(pEscenario.CodigoLocal, pEscenario.Nombre)) throw new ExcepcionTraducible("escenarios.errNombreRepetido");
            LayoutBE vigente = layoutDAL.ObtenerLayoutVigente(pEscenario.CodigoLocal);
            PlanoLocal planoVigente = vigente == null ? null : planoDAL.ObtenerPlano(vigente.CodigoLayout);
            if (planoVigente == null) throw new ExcepcionTraducible("escenarios.errSinPlano");
            if (pPlanoPropuesto == null || pPlanoPropuesto.Columnas != planoVigente.Columnas || pPlanoPropuesto.Filas != planoVigente.Filas)
                throw new ExcepcionTraducible("plano.errFormato");
            pPlanoPropuesto.MetrosPorCelda = planoVigente.MetrosPorCelda; // el escenario no cambia la escala del plano

            List<SectorListado> sectores = sectorDAL.ObtenerSectoresPorLocal(pEscenario.CodigoLocal);
            List<ExcepcionTraducible> errores = new PlanoBLL().Validar(pPlanoPropuesto, sectores);
            if (errores.Count > 0) throw errores[0];
            Dictionary<int, string> nombres = sectores.ToDictionary(s => s.CodigoSector, s => s.Nombre);
            List<int> quitados;
            List<KeyValuePair<int, string>> acciones = GeometriaPlano.CompararPlanos(planoVigente, pPlanoPropuesto, out quitados);
            if (quitados.Count > 0) throw new ExcepcionTraducible("escenarios.errSectorQuitado", string.Join(", ", quitados.Select(c => nombres.ContainsKey(c) ? nombres[c] : c.ToString())));
            foreach (int codigo in (pReubicarDestacados ?? new List<int>()).Distinct().Where(nombres.ContainsKey))
                acciones.Add(new KeyValuePair<int, string>(codigo, ACCION_REUBICAR));
            if (acciones.Count == 0) throw new ExcepcionTraducible("escenarios.errPlanoSinCambios");
            List<EscenarioCambio> cambios = acciones.Select(a => new EscenarioCambio
            {
                TipoCambio = "Modificación de sector",
                Descripcion = $"{nombres[a.Key]}: {a.Value}",
                CodigoSector = a.Key,
                Accion = a.Value
            }).ToList();

            pEscenario.Estado = EscenarioBE.ESTADO_BORRADOR;
            pEscenario.CodigoLayout = vigente.CodigoLayout;
            List<int> celdas;
            int codigoNuevo = escenarioDAL.AgregarEscenarioConCambios(pEscenario, cambios, pPlanoPropuesto, out celdas);
            digitos.ActualizarDigitoFila("Escenario", codigoNuevo);
            digitos.ActualizarDigitoFilas("EscenarioGrilla", new object[] { codigoNuevo });
            if (celdas.Count > 0) digitos.ActualizarDigitoFilas("EscenarioCelda", celdas.Cast<object>());
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}", "Crear escenario de simulación", "Gestión simulación", 2);
            return codigoNuevo;
        }
        public const string ACCION_REUBICAR = "Reubicar productos destacados";
        // Plano propuesto del escenario (null si se creó con la lista de acciones, sin dibujar)
        public PlanoLocal ObtenerPlanoEscenario(int pCodigoEscenario)
        {
            ControlAcceso.Validar(EntidadEmpresa.Escenario, pCodigoEscenario);
            return planoDAL.ObtenerPlanoEscenario(pCodigoEscenario);
        }
        public void CambiarEstado(int pCodigoEscenario, string pEstado)
        {
            ControlAcceso.Validar(EntidadEmpresa.Escenario, pCodigoEscenario);
            if (!EscenarioBE.ESTADOS.Contains(pEstado)) throw new ExcepcionTraducible("comun.datosInvalidos");
            EscenarioBE escenario = escenarioDAL.ObtenerEscenarioPorCodigo(pCodigoEscenario);
            if (escenario == null || escenario.Estado == pEstado) return;
            escenarioDAL.CambiarEstado(pCodigoEscenario, pEstado);
            digitos.ActualizarDigitoFila("Escenario", pCodigoEscenario);
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}",
                $"Cambiar estado de escenario ({escenario.Nombre}: {escenario.Estado} -> {pEstado})", "Gestión simulación", 2);
        }
        // Devuelve cuántas comparaciones guardadas se borraron junto con el escenario
        public int EliminarEscenario(int pCodigoEscenario)
        {
            ControlAcceso.Validar(EntidadEmpresa.Escenario, pCodigoEscenario);
            ResultadoEliminarEscenario resultado = escenarioDAL.EliminarEscenario(pCodigoEscenario);
            digitos.ActualizarDigitoVertical("Escenario");
            if (resultado.ComparacionesBorradas > 0) digitos.ActualizarDigitoVertical("Comparacion");
            if (resultado.IndicadoresBorrados > 0) digitos.ActualizarDigitoVertical("Indicador");
            if (resultado.RecomendacionesBorradas > 0) digitos.ActualizarDigitoVertical("Recomendacion");
            if (resultado.ReportesModificados.Count > 0) digitos.ActualizarDigitoFilas("Reporte", resultado.ReportesModificados.Cast<object>());
            if (resultado.PlanoBorrado)
            {
                digitos.ActualizarDigitoVertical("EscenarioGrilla");
                digitos.ActualizarDigitoVertical("EscenarioCelda");
            }
            SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}", "Eliminar escenario de simulación", "Gestión simulación", 2);
            return resultado.ComparacionesBorradas;
        }
    }
}
