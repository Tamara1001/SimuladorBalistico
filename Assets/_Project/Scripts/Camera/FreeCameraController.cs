namespace BallisticSimulator.Camera
{
    /// <summary>
    /// Cámara activa desde el disparo hasta el reinicio. Arranca donde estaba la de preparación
    /// (ver <see cref="CameraManager"/>), así moverla no cambia el encuadre inicial.
    /// </summary>
    public class FreeCameraController : FlyCamera { }
}
