using UnityEngine;

namespace BallisticSimulator.Targets
{
    /// <summary>
    /// Caja target de la grilla. Queda congelada hasta que un disparo está por alcanzar la estructura
    /// y avisa al SimulationManager la primera vez que recibe un golpe fuerte.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(BoxCollider))]
    public class TargetBox : MonoBehaviour
    {
        private const float MinHitSpeed = 2f; // m/s

        // ── Config (asignada por TargetSpawner) ────────────────────────────────────
        [HideInInspector] public float MassKg = 20f;
        [HideInInspector] public float SizeM  = 1f;

        private Rigidbody    _rb;
        private MeshRenderer _renderer;
        private bool         _wasHit;

        private void Awake()
        {
            _rb       = GetComponent<Rigidbody>();
            _renderer = GetComponent<MeshRenderer>();
            GetComponent<BoxCollider>().isTrigger = false;

            _rb.interpolation  = RigidbodyInterpolation.Interpolate;
            _rb.linearDamping  = 0.05f;
            _rb.angularDamping = 0.05f;

            // Evita que cajas apenas solapadas se empujen con violencia.
            _rb.maxDepenetrationVelocity = 2f;
        }

        // ── API pública ───────────────────────────────────────────────────────────

        /// <summary>Coloca la caja en su celda, quieta y congelada, lista para un nuevo disparo.</summary>
        public void Place(Vector3 position, Quaternion rotation)
        {
            _wasHit = false;

            // Descongelar antes de tocar la velocidad: con FreezeAll Unity la ignora.
            _rb.constraints = RigidbodyConstraints.None;
            if (gameObject.activeInHierarchy)
            {
                _rb.linearVelocity  = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * SizeM;
            _rb.position         = position;
            _rb.rotation         = rotation;
            _rb.mass             = MassKg;

            // Discrete por rendimiento: continuous en cientos de cajas es muy caro.
            _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _rb.constraints            = RigidbodyConstraints.FreezeAll;
        }

        public void SetMaterial(Material material) => _renderer.sharedMaterial = material;

        /// <summary>Libera la caja para que responda a las físicas.</summary>
        public void Unfreeze() => _rb.constraints = RigidbodyConstraints.None;

        /// <summary>Activa la detección continua para que una bala rápida no la atraviese.</summary>
        public void PrepareForFastImpact()
        {
            if (_rb.collisionDetectionMode != CollisionDetectionMode.Continuous)
                _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_wasHit) return;

            // Los roces antes de disparar no cuentan.
            var state = Core.GameStateManager.Instance;
            if (state != null && state.IsSetup) return;

            if (!collision.gameObject.CompareTag("Bullet") &&
                collision.relativeVelocity.sqrMagnitude <= MinHitSpeed * MinHitSpeed) return;

            _wasHit = true;
            Core.SimulationManager.Instance?.RegisterBoxHit();
        }
    }
}
