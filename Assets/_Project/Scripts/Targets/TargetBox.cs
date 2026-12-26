using UnityEngine;

namespace BallisticSimulator.Targets
{
    /// <summary>
    /// Caja target de la grilla. Queda congelada hasta que un disparo está por alcanzar la estructura
    /// y avisa al SimulationManager la primera vez que recibe un golpe fuerte.
    ///
    /// Los cambios de configuración se animan: la caja viaja y crece hasta su celda en vez de saltar.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(BoxCollider))]
    public class TargetBox : MonoBehaviour
    {
        private const float MinHitSpeed   = 2f;    // m/s
        private const float DownDistance  = 0.5f;  // en lados de caja
        private const float DownAngle     = 35f;   // grados

        /// <summary>Cómo llega la caja a su celda.</summary>
        private enum Motion { None, Slide, Appear, Leave }

        private Rigidbody    _rb;
        private MeshRenderer _renderer;
        private bool         _wasHit;

        // Celda y movimiento hacia ella
        private Vector3    _cell;
        private Quaternion _cellRotation;
        private float      _size;
        private Motion     _motion;
        private float      _start;
        private float      _duration;
        private Vector3    _fromPosition;
        private float      _fromSize;

        public bool IsMoving => _motion != Motion.None;

        private void Awake()
        {
            _rb       = GetComponent<Rigidbody>();
            _renderer = GetComponent<MeshRenderer>();
            GetComponent<BoxCollider>().isTrigger = false;

            _rb.linearDamping  = 0.05f;
            _rb.angularDamping = 0.05f;

            // Evita que cajas apenas solapadas se empujen con violencia.
            _rb.maxDepenetrationVelocity = 2f;
        }

        // ── Colocación ────────────────────────────────────────────────────────────

        public void SetMaterial(Material material) => _renderer.sharedMaterial = material;

        /// <summary>Define la celda de la caja. No la mueve: eso lo hacen los métodos de abajo.</summary>
        public void SetCell(Vector3 position, Quaternion rotation, float size, float mass)
        {
            _cell         = position;
            _cellRotation = rotation;
            _size         = size;
            _rb.mass      = mass;
        }

        /// <summary>Coloca la caja en su celda, quieta y congelada, lista para un nuevo disparo.</summary>
        public void Place()
        {
            _motion = Motion.None;
            _wasHit = false;
            Freeze();
            SetPose(_cell, _size);
            _rb.detectCollisions = true;
        }

        /// <summary>Viaja desde donde está hasta su celda, cambiando de tamaño en el camino.</summary>
        public void Slide(float duration) => Begin(Motion.Slide, 0f, duration, transform.position, transform.localScale.x);

        /// <summary>Aparece en su celda: cae desde un poco más arriba mientras crece.</summary>
        public void Appear(float delay, float duration)
        {
            Begin(Motion.Appear, delay, duration, _cell + Vector3.up * (_size * 0.7f), 0f);
            SetPose(_fromPosition, 0f);
        }

        /// <summary>Se achica en el lugar. Al terminar hay que devolverla a la reserva.</summary>
        public void Leave(float duration) => Begin(Motion.Leave, 0f, duration, transform.position, transform.localScale.x);

        private void Begin(Motion motion, float delay, float duration, Vector3 from, float fromSize)
        {
            _wasHit = false;
            Freeze();
            _rb.detectCollisions = false; // en el camino se superponen
            _motion       = motion;
            _start        = Time.unscaledTime + delay;
            _duration     = duration;
            _fromPosition = from;
            _fromSize     = fromSize;
        }

        /// <summary>Avanza la animación. Devuelve false cuando la caja ya llegó.</summary>
        public bool Tick()
        {
            if (_motion == Motion.None) return false;

            float t = Mathf.Clamp01((Time.unscaledTime - _start) / _duration);
            switch (_motion)
            {
                case Motion.Slide:
                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    SetPose(Vector3.Lerp(_fromPosition, _cell, eased), Mathf.Lerp(_fromSize, _size, eased));
                    break;
                case Motion.Appear:
                    SetPose(Vector3.Lerp(_fromPosition, _cell, t * t), _size * EaseOutBack(t));
                    break;
                case Motion.Leave:
                    SetPose(_fromPosition, _fromSize * (1f - t * t));
                    break;
            }

            if (t < 1f) return true;
            if (_motion == Motion.Leave) _motion = Motion.None;
            else Place();
            return false;
        }

        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.4f;
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        private void SetPose(Vector3 position, float size)
        {
            transform.SetPositionAndRotation(position, _cellRotation);
            transform.localScale = Vector3.one * Mathf.Max(size, 0.0001f);
            _rb.position         = position;
            _rb.rotation         = _cellRotation;
        }

        private void Freeze()
        {
            // Descongelar antes de tocar la velocidad: con FreezeAll Unity la ignora.
            _rb.constraints = RigidbodyConstraints.None;
            if (gameObject.activeInHierarchy)
            {
                _rb.linearVelocity  = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            // Discrete por rendimiento: continuous en cientos de cajas es muy caro.
            _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _rb.interpolation          = RigidbodyInterpolation.None;
            _rb.constraints            = RigidbodyConstraints.FreezeAll;
        }

        // ── Disparo ───────────────────────────────────────────────────────────────

        /// <summary>Libera la caja para que responda a las físicas.</summary>
        public void Unfreeze()
        {
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.constraints   = RigidbodyConstraints.None;
        }

        /// <summary>Activa la detección continua para que una bala rápida no la atraviese.</summary>
        public void PrepareForFastImpact()
        {
            if (_rb.collisionDetectionMode != CollisionDetectionMode.Continuous)
                _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        /// <summary>Cuenta la caja como golpeada. Solo la primera vez de cada tiro.</summary>
        public void NotifyHit()
        {
            if (_wasHit) return;
            _wasHit = true;
            Core.SimulationManager.Instance?.RegisterBoxHit();
        }

        /// <summary>La caja se salió de su lugar o quedó volcada.</summary>
        public bool IsDown =>
            Vector3.Distance(transform.position, _cell) > _size * DownDistance ||
            Quaternion.Angle(transform.rotation, _cellRotation) > DownAngle;

        private void OnCollisionEnter(Collision collision)
        {
            if (_wasHit) return;

            // Los roces antes de disparar no cuentan.
            var state = Core.GameStateManager.Instance;
            if (state != null && state.IsSetup) return;

            if (!collision.gameObject.CompareTag("Bullet") &&
                collision.relativeVelocity.sqrMagnitude <= MinHitSpeed * MinHitSpeed) return;

            NotifyHit();
        }
    }
}
