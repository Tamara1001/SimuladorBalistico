using UnityEngine;

namespace BallisticSimulator.Environment
{
    /// <summary>Globo cautivo: se mece despacio alrededor de su lugar.</summary>
    public class Balloon : MonoBehaviour
    {
        [SerializeField] private float _height = 0.5f;
        [SerializeField] private float _tilt   = 3f;
        [SerializeField] private float _speed  = 0.35f;

        private Vector3 _rest;
        private float   _phase;

        private void Awake()
        {
            _rest  = transform.localPosition;
            _phase = _rest.x + _rest.z;
        }

        private void Update()
        {
            // Tiempo real: el decorado no se acelera con la simulación ni se frena con la cámara lenta.
            float t = Time.unscaledTime * _speed + _phase;
            transform.localPosition = _rest + Vector3.up * (Mathf.Sin(t) * _height);
            transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f) * _tilt, t * 6f, Mathf.Cos(t * 0.7f) * _tilt);
        }
    }
}
