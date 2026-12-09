using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;

namespace SERVICIO.Logica
{
    #region Observer — Observador
    public interface IObservadorIdioma
    {
        void ActualizarIdioma(Idioma pIdioma);
    }
    #endregion
}
