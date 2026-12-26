using UnityEngine;

namespace BallisticSimulator.Camera
{
    /// <summary>
    /// Vuelo de cámara: arrastrar con cualquier botón para mirar, WASD y Q/E para moverse, rueda para avanzar y Shift
    /// para ir rápido. Usa tiempo sin escalar, así funciona con la simulación pausada.
    /// </summary>
    public abstract class FlyCamera : MonoBehaviour
    {
        private const float MinHeight = 0.4f;
        private const float MaxReach  = 230f;

        [Header("Velocidades")]
        [SerializeField] private float _moveSpeed      = 18f;
        [SerializeField] private float _fastMultiplier = 3f;
        [SerializeField] private float _lookSpeed      = 0.18f;
        [SerializeField] private float _zoomStep       = 3f;

        [Header("Suavizado")]
        [SerializeField] private float _smoothing = 16f;

        private UnityEngine.Camera _camera;

        private float      _yaw;
        private float      _pitch;
        private bool       _looking;
        private Vector3    _targetPosition;
        private Vector3    _position;
        private Quaternion _rotation;

        private void Awake() => _camera = GetComponent<UnityEngine.Camera>();

        protected virtual void OnEnable() => SyncTargetToTransform();

        protected virtual void OnDisable() => SetLooking(false);

        /// <summary>Toma la posición y rotación actuales del transform como punto de partida.</summary>
        public void SyncTargetToTransform()
        {
            _targetPosition = _position = transform.position;
            _rotation       = transform.rotation;
            _yaw            = transform.eulerAngles.y;
            _pitch          = Mathf.DeltaAngle(0f, transform.eulerAngles.x); // evita el salto de 350° a -10°
        }

        private void LateUpdate()
        {
            _camera.rect = CameraInput.Viewport;

            // Una pestaña en segundo plano puede volver con un salto de tiempo enorme.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (CameraInput.LookPressedThisFrame) SetLooking(true);
            else if (_looking && !CameraInput.LookHeld) SetLooking(false);

            if (_looking)
            {
                Vector2 delta = CameraInput.LookDelta;
                _yaw   += delta.x * _lookSpeed;
                _pitch  = Mathf.Clamp(_pitch - delta.y * _lookSpeed, -85f, 85f);
            }

            float speed = _moveSpeed * (CameraInput.Fast ? _fastMultiplier : 1f);
            _targetPosition += CameraInput.Move(transform) * (speed * dt);
            _targetPosition += transform.forward * (CameraInput.Zoom * _zoomStep);

            _targetPosition.x = Mathf.Clamp(_targetPosition.x, -MaxReach, MaxReach);
            _targetPosition.y = Mathf.Clamp(_targetPosition.y, MinHeight, MaxReach);
            _targetPosition.z = Mathf.Clamp(_targetPosition.z, -MaxReach, MaxReach);

            float blend = 1f - Mathf.Exp(-_smoothing * dt);
            _position = Vector3.Lerp(_position, _targetPosition, blend);
            _rotation = Quaternion.Slerp(_rotation, Quaternion.Euler(_pitch, _yaw, 0f), blend);

            transform.SetPositionAndRotation(
                _position + _rotation * CameraShake.Offset,
                _rotation * Quaternion.Euler(0f, 0f, CameraShake.Roll));
        }

        private void SetLooking(bool looking)
        {
            if (_looking == looking) return;
            _looking         = looking;
            Cursor.lockState = looking ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible   = !looking;
        }
    }
}
