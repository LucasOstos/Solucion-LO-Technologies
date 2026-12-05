using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BE;
using DAL;

namespace SERVICIO.Logica
{
    public class Backup
    {
        public string NombreArchivo { get; set; }
        public DateTime Fecha { get; set; }
        public string Tamanio { get; set; }
        public string Tipo { get; set; }
        public bool Exitoso { get; set; }
        public string RutaArchivo { get; set; }
    }
    public class BackupRestore
    {
        private BackupRestoreDAL backupRestoreDAL = new BackupRestoreDAL();
        private const string rutaBackups = @"C:\BackupsLOTechnologies\";
        public List<Backup> ObtenerBackups()
        {
            var backups = new List<Backup>();
            if (!Directory.Exists(rutaBackups))
            {
                return backups;
            }
            var archivos = Directory.GetFiles(rutaBackups, "*.bak").Select(ruta => new FileInfo(ruta)).OrderByDescending(f => f.CreationTime);
            foreach (var archivo in archivos)
            {
                backups.Add(new Backup
                {
                    NombreArchivo = archivo.Name,
                    Fecha = archivo.CreationTime,
                    Tamanio = FormatearTamanio(archivo.Length),
                    Tipo = "Manual",
                    Exitoso = true,
                    RutaArchivo = archivo.FullName
                });
            }
            return backups;
        }
        public Backup ObtenerBackupPorNombreArchivo(string pNombreArchivo)
        {
            return ObtenerBackups().Find(b => b.NombreArchivo == pNombreArchivo);
        }
        public Backup RealizarBackup()
        {
            if (!Directory.Exists(rutaBackups))
            {
                Directory.CreateDirectory(rutaBackups);
            }
            string nombreArchivo;
            try
            {
                nombreArchivo = backupRestoreDAL.RealizarBackup(rutaBackups);
            }
            catch (SqlException error)
            {
                throw TraducirErrorSql(error, "backup");
            }
            SucesoServicio.Instancia.RegistrarSuceso(NombreUsuario(), "Realizar backup/restore", "Seguridad", 1);
            return ObtenerBackupPorNombreArchivo(nombreArchivo);
        }
        public void RealizarRestore(string pNombreArchivo)
        {
            Backup backup = ObtenerBackupPorNombreArchivo(pNombreArchivo);
            if (backup == null)
            {
                throw new FileNotFoundException("El backup seleccionado ya no existe en el servidor.");
            }
            try
            {
                backupRestoreDAL.RealizarRestore(backup.RutaArchivo);
            }
            catch (SqlException error)
            {
                throw TraducirErrorSql(error, "restore");
            }
            SucesoServicio.Instancia.RegistrarSuceso(NombreUsuario(), "Realizar backup/restore", "Seguridad", 1);
            CifrarDespuesDeRestore();
        }
        public void RealizarRestoreDigito(string pRutaArchivo)
        {
            backupRestoreDAL.RealizarRestore(pRutaArchivo);
            CifrarDespuesDeRestore();

            if (Sesion.Instancia.IsLogueado())
            {
                SucesoServicio.Instancia.RegistrarSuceso($"{Sesion.Instancia.Usuario.Nombre} {Sesion.Instancia.Usuario.Apellido}", "Restore (integridad)", "Seguridad", 1);
            }
        }
        // Un backup anterior al cifrado trae los datos sensibles en texto normal (y columnas más chicas):
        // se vuelven a cifrar. Si falla, el restore igual quedó hecho; el error queda en la bitácora.
        private void CifrarDespuesDeRestore()
        {
            try
            {
                new MigracionCifrado().CifrarDatosPendientes();
            }
            catch (Exception error)
            {
                try
                {
                    SucesoServicio.Instancia.RegistrarSuceso(NombreUsuario(), Recortar($"Error al cifrar datos después del restore — {error.Message}"), "Seguridad", 3);
                }
                catch (Exception)
                {
                    // Sin bitácora disponible no hay dónde registrarlo
                }
            }
        }
        private static string Recortar(string pTexto)
        {
            return pTexto.Length <= 230 ? pTexto : pTexto.Substring(0, 230);
        }
        public bool ValidarArchivoBackup(string pRutaArchivo)
        {
            return backupRestoreDAL.ValidarArchivoBackup(pRutaArchivo);
        }
        #region Errores de SQL Server
        // Números de error de SQL Server agrupados por causa
        private static readonly int[] ERRORES_PERMISOS = { 229, 262, 300, 916, 3110, 5011, 15247 }; // falta de permisos del login
        private static readonly int[] ERRORES_CARPETA = { 3201 };                                   // SQL Server no puede abrir el archivo / la carpeta
        private static readonly int[] ERRORES_ARCHIVO = { 3119, 3203, 3241, 3242, 3243 };           // el archivo no es un backup válido

        // Registra el error técnico en la bitácora (criticidad alta) y devuelve un mensaje entendible para la pantalla
        private ExcepcionTraducible TraducirErrorSql(SqlException pError, string pOperacion)
        {
            List<int> numeros = pError.Errors.Cast<SqlError>().Select(e => e.Number).ToList();
            string detalle = string.Join(" | ", pError.Errors.Cast<SqlError>().Select(e => $"{e.Number}: {e.Message}"));
            if (detalle.Length > 230) detalle = detalle.Substring(0, 230); // la descripción de la bitácora tiene largo limitado
            try
            {
                SucesoServicio.Instancia.RegistrarSuceso(NombreUsuario(), $"Error en {pOperacion} — {detalle}", "Seguridad", 3);
            }
            catch (Exception)
            {
                // Si la base quedó inaccesible no se puede registrar; igual se muestra el mensaje
            }
            if (numeros.Any(n => ERRORES_PERMISOS.Contains(n))) return new ExcepcionTraducible("backup.errSinPermisos");
            if (numeros.Any(n => ERRORES_CARPETA.Contains(n))) return new ExcepcionTraducible("backup.errCarpeta", rutaBackups);
            if (numeros.Any(n => ERRORES_ARCHIVO.Contains(n))) return new ExcepcionTraducible("backup.errArchivoInvalido");
            return new ExcepcionTraducible(pOperacion == "backup" ? "backup.errRealizar" : "comun.errRestaurar");
        }
        private static string NombreUsuario()
        {
            Usuario usuario = Sesion.Instancia.Usuario;
            return usuario == null ? "Sistema" : $"{usuario.Nombre} {usuario.Apellido}";
        }
        #endregion

        private string FormatearTamanio(long bytes)
        {
            double mb = bytes / 1024.0 / 1024.0;
            return mb < 1 ? $"{bytes / 1024.0:0} KB" : $"{mb:0.0} MB";
        }
    }
}
