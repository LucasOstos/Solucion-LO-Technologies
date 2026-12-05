using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DAL
{
    /// <summary>
    /// Cifrado reversible de los datos sensibles. Lo implementa SERVICIO.Logica.Encriptado (AES) y se conecta
    /// al iniciar la aplicación (Global.asax). La DAL no puede usar SERVICIO directamente porque SERVICIO
    /// depende de la DAL: por eso la DAL define la interfaz y SERVICIO la implementa (inversión de dependencias).
    /// </summary>
    public interface ICifradorDatos
    {
        string Cifrar(string pTexto);
        string Descifrar(string pTextoCifrado);
    }

    /// <summary>
    /// Cifrado de campos en la DAL: se cifra justo antes de guardar y se descifra al leer.
    /// BE, BLL y GUI siempre trabajan con el texto normal.
    /// El cifrado es determinístico (mismo texto → mismo cifrado), así que se puede buscar por igualdad
    /// (por ejemplo, el email en el inicio de sesión). Ordenar y buscar "contiene" se hace en C# después de descifrar.
    /// </summary>
    public static class CifradoCampos
    {
        private static ICifradorDatos cifrador;
        private static readonly CultureInfo CULTURA = CultureInfo.GetCultureInfo("es-ES");

        // Orden alfabético sin distinguir mayúsculas (como el ORDER BY de SQL Server)
        public static readonly StringComparer COMPARADOR = StringComparer.Create(CULTURA, true);

        // Campos cifrados de cada tabla: tabla → (clave primaria, columnas). Lo usa la migración de datos existentes.
        public static readonly Dictionary<string, Tuple<string, string[]>> CAMPOS = new Dictionary<string, Tuple<string, string[]>>
        {
            { "Usuario", Tuple.Create("UsuarioDNI", new[] { "UsuarioNombre", "UsuarioApellido", "UsuarioEmail" }) },
            { "Empresa", Tuple.Create("CodigoEmpresa", new[] { "RazonSocial", "CUIT", "Correo", "Telefono", "Direccion" }) },
            { "Local", Tuple.Create("CodigoLocal", new[] { "Nombre", "Direccion", "Telefono", "Observaciones" }) },
            { "Producto", Tuple.Create("CodigoProducto", new[] { "Nombre", "Descripcion" }) },
            { "Categoria", Tuple.Create("CodigoCategoria", new[] { "Nombre", "Descripcion" }) },
            { "Sector", Tuple.Create("CodigoSector", new[] { "Nombre", "Descripcion" }) },
            { "Layout", Tuple.Create("CodigoLayout", new[] { "Nombre", "Descripcion" }) },
            { "Escenario", Tuple.Create("CodigoEscenario", new[] { "Nombre", "Descripcion", "Objetivo" }) }
        };

        public static void Configurar(ICifradorDatos pCifrador)
        {
            cifrador = pCifrador;
        }
        private static ICifradorDatos Cifrador
        {
            get
            {
                if (cifrador == null) throw new InvalidOperationException("El cifrado de datos no está configurado: falta CifradoCampos.Configurar en Global.asax (Application_Start).");
                return cifrador;
            }
        }

        // Para guardar: null y "" quedan igual (no hay nada que proteger y se conservan los NULL de la base)
        public static string Cifrar(string pTexto)
        {
            if (string.IsNullOrEmpty(pTexto)) return pTexto;
            return Cifrador.Cifrar(pTexto);
        }
        // Para leer un campo que puede ser NULL: devuelve null si es NULL
        public static string Descifrar(object pValor)
        {
            if (pValor == null || pValor == DBNull.Value) return null;
            string texto = pValor.ToString();
            if (texto.Length == 0) return texto;
            try
            {
                return Cifrador.Descifrar(texto);
            }
            catch (FormatException)
            {
                return texto; // todavía no está cifrado (dato anterior a la migración)
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                return texto;
            }
        }
        // Para leer un campo que antes se leía con ToString(): devuelve "" si es NULL
        public static string DescifrarTexto(object pValor)
        {
            return Descifrar(pValor) ?? "";
        }
        // true si el valor ya está cifrado con la clave actual (cifrar lo descifrado da exactamente lo mismo)
        public static bool EstaCifrado(string pValor)
        {
            if (string.IsNullOrEmpty(pValor)) return true;
            try
            {
                string descifrado = Cifrador.Descifrar(pValor);
                return Cifrador.Cifrar(descifrado) == pValor;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                return false;
            }
        }

        // El email se guarda en minúsculas y sin espacios: como se busca por igualdad sobre el texto cifrado,
        // "Ana@Mail.com" y "ana@mail.com" tienen que dar el mismo cifrado
        public static string NormalizarEmail(string pEmail)
        {
            return pEmail == null ? null : pEmail.Trim().ToLowerInvariant();
        }
        // Equivalente a LIKE '%busqueda%' de SQL Server (sin distinguir mayúsculas)
        public static bool Contiene(string pTexto, string pBusqueda)
        {
            if (string.IsNullOrEmpty(pBusqueda)) return true;
            return pTexto != null && CULTURA.CompareInfo.IndexOf(pTexto, pBusqueda, CompareOptions.IgnoreCase) >= 0;
        }
        // Equivalente a UPPER(LTRIM(RTRIM(a))) = UPPER(b): mismo texto sin importar mayúsculas ni espacios en los extremos
        public static bool MismoTexto(string pA, string pB)
        {
            return CULTURA.CompareInfo.Compare((pA ?? "").Trim(), (pB ?? "").Trim(), CompareOptions.IgnoreCase) == 0;
        }
    }
}
