using UnityEngine;

namespace BallisticSimulator.Camera
{
    /// <summary>
    /// Sacudida de cámara compartida. Las cámaras suman <see cref="Offset"/> al final de su movimiento,
    /// así la sacudida no se acumula en su posición.
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        private const float Decay     = 2.6f; // por segundo
        private const float Frequency = 24f;
        private const float MaxOffset = 0.28f;
        private const float MaxRoll   = 1.2f;

        private static float _trauma;

        public static Vector3 Offset { get; private set; }
        public static float   Roll   { get; private set; }

        /// <summary>Suma sacudida. 0.3 es leve; 1 es el máximo.</summary>
        public static void Add(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

        private void OnDisable()
        {
            _trauma = 0f;
            Offset  = Vector3.zero;
            Roll    = 0f;
        }

        private void Update()
        {
            _trauma = Mathf.Max(0f, _trauma - Decay * Time.unscaledDeltaTime);

            float strength = _trauma * _trauma;
            float t        = Time.unscaledTime * Frequency;
            Offset = new Vector3(Noise(0f, t), Noise(7f, t), 0f) * (MaxOffset * strength);
            Roll   = Noise(13f, t) * MaxRoll * strength;
        }

        private static float Noise(float seed, float t) => Mathf.PerlinNoise(seed, t) * 2f - 1f;
    }
}
