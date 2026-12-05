using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;

namespace SERVICIO.Logica
{
    /// <summary>
    /// Patrón Observer — rol: OBSERVADOR (interfaz). Lo que recibe el aviso del sujeto cuando cambia el idioma.
    /// Observador concreto: PaginaBase (todas las páginas heredan de ella).
    /// </summary>
    #region Observer — Observador
    public interface IObservadorIdioma
    {
        void ActualizarIdioma(Idioma pIdioma);
    }
    #endregion
}
