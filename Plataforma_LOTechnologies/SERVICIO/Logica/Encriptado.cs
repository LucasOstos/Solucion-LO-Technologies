using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using DAL;

namespace SERVICIO.Logica
{
    // Patrón Singleton: una única instancia compartida por toda la aplicación (Encriptado.Instancia)
    // Implementa ICifradorDatos para que la DAL cifre los datos sensibles con AES sin depender de SERVICIO
    public class Encriptado : ICifradorDatos
    {
        #region Singleton
        private static Encriptado instancia;
        public static Encriptado Instancia
        {
            get
            {
                if (instancia == null)
                {
                    instancia = new Encriptado();
                }
                return instancia;
            }
        }
        // Constructor privado: nadie puede crear otra instancia con new
        private Encriptado() { }
        #endregion
        #region Clave AES (Web.config)
        // La clave y el vector de AES-128 se leen de Web.config (ClaveAES y VectorAES, 16 caracteres cada uno),
        // así no quedan escritos en el código fuente
        private static byte[] claveLeida;
        private static byte[] ivLeido;
        private static byte[] clave
        {
            get { return claveLeida ?? (claveLeida = LeerClave("ClaveAES")); }
        }
        private static byte[] iv
        {
            get { return ivLeido ?? (ivLeido = LeerClave("VectorAES")); }
        }
        private static byte[] LeerClave(string pNombre)
        {
            string valor = ConfigurationManager.AppSettings[pNombre];
            if (string.IsNullOrEmpty(valor))
                throw new InvalidOperationException($"Falta la clave '{pNombre}' en appSettings del Web.config (16 caracteres).");
            byte[] bytes = Encoding.UTF8.GetBytes(valor);
            if (bytes.Length != 16)
                throw new InvalidOperationException($"La clave '{pNombre}' del Web.config tiene que tener exactamente 16 caracteres (tiene {bytes.Length} bytes).");
            return bytes;
        }
        #endregion
        public string EncriptarContraseña(string contraseña) //SHA256
        {
            using (SHA256 encrypt = SHA256.Create())
            {
                byte[] bytes = encrypt.ComputeHash(Encoding.UTF8.GetBytes(contraseña));
                StringBuilder SB = new StringBuilder();
                for (int x = 0; x < bytes.Length; x++)
                {
                    SB.Append(bytes[x].ToString("x2"));
                }
                return SB.ToString();
            }
        }
        public string FirmarHMAC(string pTexto)
        {
            using (HMACSHA256 hmac = new HMACSHA256(clave))
            {
                byte[] bytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(pTexto));
                StringBuilder SB = new StringBuilder();
                for (int x = 0; x < bytes.Length; x++)
                {
                    SB.Append(bytes[x].ToString("x2"));
                }
                return SB.ToString();
            }
        }
        #region Cifrado de datos sensibles (ICifradorDatos, lo usa la DAL)
        public string Cifrar(string pTexto)
        {
            return EncriptacionReversible(pTexto);
        }
        public string Descifrar(string pTextoCifrado)
        {
            return DesencriptacionReversible(pTextoCifrado);
        }
        #endregion
        public string EncriptacionReversible(string pTexto) //AES
        {
            using (Aes aes = Aes.Create())
            {
                aes.Key = clave;
                aes.IV = iv;
                ICryptoTransform encriptador = aes.CreateEncryptor(aes.Key, aes.IV);
                using (MemoryStream ms = new MemoryStream())
                {
                    using (CryptoStream cs = new CryptoStream(ms, encriptador, CryptoStreamMode.Write))
                    {
                        using (StreamWriter sw = new StreamWriter(cs))
                        {
                            sw.Write(pTexto);
                            sw.Close();
                            return Convert.ToBase64String(ms.ToArray());
                        }
                    }
                }
            }
        }
        public string DesencriptacionReversible(string pTexto) //AES
        {
            using (Aes aes = Aes.Create())
            {
                aes.Key = clave;
                aes.IV = iv;
                ICryptoTransform desencriptador = aes.CreateDecryptor(aes.Key, aes.IV);
                using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(pTexto)))
                {
                    using (CryptoStream cs = new CryptoStream(ms, desencriptador, CryptoStreamMode.Read))
                    {
                        using (StreamReader sr = new StreamReader(cs))
                        {
                            return sr.ReadToEnd();
                        }
                    }
                }
            }
        }
    }
}
