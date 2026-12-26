using System;
using System.Collections.Generic;
using BallisticSimulator.Targets;
using UnityEngine;

namespace BallisticSimulator.Physics
{
    /// <summary>
    /// Proyectil con físicas nativas de Unity (Rigidbody, OnCollisionEnter y Continuous Dynamic).
    /// La resistencia al aire es nula para que el vuelo coincida con el preview analítico.
    ///
    /// El collider mide exactamente el radio configurado. Lo que se agranda es solo la malla
    /// (<see cref="_visual"/>), porque una bala de pocos milímetros sería invisible en pantalla.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public class BulletController : MonoBehaviour
    {
        private const float VisualMagnification = 4f;
        private const float MinVisualDiameter   = 0.45f;
        private const float MaxVisualDiameter   = 1.4f;
        private const float LookAheadSteps      = 2f;

        [Tooltip("Malla de la bala. Se escala aparte del collider para que siempre se vea.")]
        [SerializeField] private Transform _visual;
        [SerializeField] private TrailRenderer _trail;

        // ── Parámetros de vuelo (asignados por SimulationManager) ─────────────────
        [HideInInspector] public Vector3 Origin;
        [HideInInspector] public float   AngleDegrees;
        [HideInInspector] public float   InitialVelocity;
        [HideInInspector] public float   BulletRadiusMm;
        [HideInInspector] public float   BulletMassG;
        [HideInInspector] public float   Gravity;

        // ── Estado interno ────────────────────────────────────────────────────────
        private float _elapsedTime;
        private bool  _flying;
        private bool  _targetsWarned;
        private float _groundY;

        private Rigidbody      _rb;
        private SphereCollider _col;

        private readonly RaycastHit[]  _lookAheadHits = new RaycastHit[32];
        private readonly List<Vector3> _path          = new List<Vector3>(256);

        // ── Eventos ───────────────────────────────────────────────────────────────
        /// <summary>
        /// Se dispara justo antes del contacto con una caja, para descongelar la estructura
        /// y que la bala no rebote contra una pared rígida.
        /// </summary>
        public event Action OnTargetAhead;

        /// <summary>Se dispara cuando la bala toca el suelo. Parámetros: posición y tiempo de vuelo.</summary>
        public event Action<Vector3, float> OnLanded;

        /// <summary>
        /// Se dispara cuando la bala golpea un target.
        /// Parámetros: posición, tiempo, target, velocidad relativa e impulso.
        /// </summary>
        public event Action<Vector3, float, GameObject, float, float> OnHit;

        // ── Propiedades de lectura ────────────────────────────────────────────────
        public float ElapsedTime => _elapsedTime;
        public bool  IsFlying    => _flying;

        /// <summary>Altura máxima alcanzada, en metros sobre la boca del cañón.</summary>
        public float MaxHeightReached { get; private set; }

        /// <summary>Recorrido real del último vuelo, para comparar un tiro con el siguiente.</summary>
        public IReadOnlyList<Vector3> Path => _path;

        // ── Unity ────────────────────────────────────────────────────────────────
        private void Awake()
        {
            _rb  = GetComponent<Rigidbody>();
            _col = GetComponent<SphereCollider>();
            _col.isTrigger = false; // Si está en true, nunca choca.

            _rb.linearDamping          = 0f;
            _rb.angularDamping         = 0f;
            _rb.interpolation          = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        /// <summary>Inicia el vuelo de la bala desde <see cref="Origin"/>.</summary>
        public void Launch(float groundY = 0f)
        {
            _groundY         = groundY;
            _elapsedTime     = 0f;
            _flying          = true;
            _targetsWarned   = false;
            MaxHeightReached = 0f;

            float radius = Mathf.Max(0.001f, BulletRadiusMm / 1000f);
            transform.localScale = Vector3.one;
            transform.position   = Origin;
            _rb.position         = Origin;
            _col.radius          = radius;

            float visualDiameter = Mathf.Clamp(radius * 2f * VisualMagnification, MinVisualDiameter, MaxVisualDiameter);
            if (_visual != null)
            {
                _visual.localScale    = Vector3.one * visualDiameter;
                _visual.localPosition = Vector3.zero;
            }

            if (_trail != null)
            {
                _trail.widthMultiplier = visualDiameter * 0.8f;
                _trail.Clear();
                _trail.emitting = true;
            }

            _path.Clear();
            _path.Add(Origin);

            _rb.mass        = Mathf.Max(0.0001f, BulletMassG / 1000f); // gramos → kg
            _rb.isKinematic = false;
            _rb.useGravity  = true;
            UnityEngine.Physics.gravity = new Vector3(0f, -Gravity, 0f);

            _rb.linearVelocity  = BulletPhysics.Velocity(AngleDegrees, InitialVelocity, Gravity, 0f);
            _rb.angularVelocity = Vector3.zero;
        }

        private void FixedUpdate()
        {
            if (!_flying) return;

            _elapsedTime += Time.fixedDeltaTime;
            _path.Add(transform.position);

            float height = transform.position.y - Origin.y;
            if (height > MaxHeightReached) MaxHeightReached = height;

            Vector3 velocity = _rb.linearVelocity;
            if (velocity.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(velocity.normalized);

            WarnTargetsAhead(velocity);

            // El plano del suelo es finito: si la bala se va más lejos, la detenemos igual a esa altura.
            if (transform.position.y <= _groundY)
            {
                var landing = new Vector3(transform.position.x, _groundY, transform.position.z);
                _rb.isKinematic    = true;
                transform.position = landing + Vector3.up * _col.radius;
                TriggerLanded(landing);
            }
        }

        private void LateUpdate()
        {
            if (_visual == null) return;

            // La malla es más grande que el collider: levantarla para que no se hunda en el piso.
            Vector3 pos    = transform.position;
            float   radius = _visual.localScale.y * 0.5f;
            _visual.position = new Vector3(pos.x, Mathf.Max(pos.y, _groundY + radius), pos.z);
        }

        /// <summary>
        /// Mira el tramo que la bala recorre en los próximos pasos de física. Las cajas de ese tramo
        /// pasan a detección continua, porque a alta velocidad la bala las atravesaría.
        /// </summary>
        private void WarnTargetsAhead(Vector3 velocity)
        {
            float distance = velocity.magnitude * Time.fixedDeltaTime * LookAheadSteps;
            if (distance <= 0f) return;

            int count = UnityEngine.Physics.SphereCastNonAlloc(
                transform.position, _col.radius, velocity.normalized, _lookAheadHits, distance);

            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (!_lookAheadHits[i].collider.TryGetComponent(out TargetBox box)) continue;
                box.PrepareForFastImpact();
                found = true;
            }

            if (!found || _targetsWarned) return;
            _targetsWarned = true;
            OnTargetAhead?.Invoke();
        }

        // ── Detección de colisiones (requisito académico) ─────────────────────────
        private void OnCollisionEnter(Collision collision)
        {
            if (!_flying) return;

            Vector3 hitPoint = collision.GetContact(0).point;

            if (collision.gameObject.CompareTag("Target"))
            {
                _flying = false;
                _path.Add(hitPoint);
                OnHit?.Invoke(hitPoint, _elapsedTime, collision.gameObject,
                    collision.relativeVelocity.magnitude, collision.impulse.magnitude);
            }
            else if (collision.gameObject.CompareTag("Ground"))
            {
                TriggerLanded(hitPoint);
            }
        }

        private void TriggerLanded(Vector3 pos)
        {
            if (!_flying) return;
            _flying = false;
            _path.Add(pos);
            // La bala no se desactiva: queda visible en el piso hasta el próximo tiro.
            OnLanded?.Invoke(pos, _elapsedTime);
        }
    }
}
