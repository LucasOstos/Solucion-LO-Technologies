using System;

#region Builder — Constructor abstracto
public interface IConstructorReporte
{
    // Primer paso: prepara un reporte vacío con los datos ya calculados
    void Iniciar(DatosReporte pDatos);

    // Pasos opcionales: cada uno agrega una sección
    void AgregarResumen();
    void AgregarEvolucion();
    void AgregarIndicadores();
    void AgregarRecomendaciones();
    void AgregarComparacion();
    void AgregarOportunidades();
    void AgregarStock();
    void AgregarHistorial();
    void AgregarProductos();

    // Último paso: devuelve el producto terminado (el archivo del reporte)
    byte[] ObtenerResultado();
}
#endregion
