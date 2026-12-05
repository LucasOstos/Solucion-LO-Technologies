using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;

namespace SERVICIO.Logica
{
    /// <summary>
    /// Patrón Observer — rol: SUJETO (interfaz). Lleva la lista de observadores y les avisa cuando cambia el idioma.
    /// Sujeto concreto: GestorIdioma.
    /// </summary>
    #region Observer — Sujeto
    public interface ISujetoIdioma
    {
        void Suscribir(IObservadorIdioma pObservador);
        void Desuscribir(IObservadorIdioma pObservador);
        void Notificar(Idioma pIdioma);
    }
    #endregion
}
