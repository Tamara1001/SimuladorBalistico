using UnityEngine;

namespace BallisticSimulator.Environment
{
    /// <summary>Giro constante, para los molinos.</summary>
    public class Spinner : MonoBehaviour
    {
        [SerializeField] private float _degreesPerSecond = 40f;

        // Tiempo real: el decorado no se acelera con la simulación.
        private void Update() => transform.Rotate(0f, 0f, _degreesPerSecond * Time.unscaledDeltaTime, Space.Self);
    }
}
