using System;

/// <summary>
/// Patrón Builder — rol: DIRECTOR.
/// Conoce la receta del reporte: qué secciones van, según lo que eligió el usuario, y en qué orden.
/// Trabaja con cualquier IConstructorReporte, así que la misma receta serviría para otro formato
/// (por ejemplo, un constructor que arme un Excel) sin cambiar esta clase.
/// </summary>
#region Builder — Director
public class DirectorReporte
{
    private readonly IConstructorReporte constructor;

    public DirectorReporte(IConstructorReporte pConstructor)
    {
        if (pConstructor == null) throw new ArgumentNullException(nameof(pConstructor));
        constructor = pConstructor;
    }

    // Arma el reporte completo y devuelve el producto que entrega el constructor
    public byte[] Construir(DatosReporte pDatos)
    {
        constructor.Iniciar(pDatos);
        if (pDatos.IncluirResumen) constructor.AgregarResumen();
        if (pDatos.IncluirEvolucion) constructor.AgregarEvolucion();
        if (pDatos.IncluirIndicadores) constructor.AgregarIndicadores();
        if (pDatos.IncluirRecomendaciones) constructor.AgregarRecomendaciones();
        if (pDatos.IncluirComparacion) constructor.AgregarComparacion();
        if (pDatos.IncluirOportunidades) constructor.AgregarOportunidades();
        if (pDatos.IncluirStock) constructor.AgregarStock();
        if (pDatos.IncluirHistorial) constructor.AgregarHistorial();
        if (pDatos.IncluirProductos) constructor.AgregarProductos();
        return constructor.ObtenerResultado();
    }
}
#endregion
