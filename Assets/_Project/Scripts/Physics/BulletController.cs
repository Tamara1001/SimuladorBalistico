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
    /// Hasta el primer contacto el collider mide exactamente el radio configurado. Lo que se agranda es solo
    /// la malla (<see cref="_visual"/>), porque una bala de pocos milímetros sería invisible en pantalla.
    ///
    /// Los golpes contra las cajas se resuelven con un barrido del tramo que la bala recorre en cada paso.
    /// La detección continua del motor pierde a las balas chicas: entraban en la caja y seguían de largo.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public class BulletController : MonoBehaviour
    {
        private const float VisualMagnification = 4f;
        private const float MinVisualDiameter   = 0.34f;
        private const float MaxVisualDiameter   = 1.4f;
        private const float LookAheadSteps      = 2f;
        private const float Restitution         = 0.25f; // rebote contra la madera
        private const float MaxBounceSpeed      = 5f;    // una bala rápida se frena en la madera en vez de rebotar
        private const float MinSweepSpeed       = 3f;    // más lento que esto alcanza con el motor de física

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
        private bool  _touched;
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
            _touched         = false;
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
            SweepTargets();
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

            if (found) WarnOnce();
        }

        // ── Golpes ────────────────────────────────────────────────────────────────

        /// <summary>
        /// Busca la primera caja en el tramo que se va a recorrer en este paso y le transfiere la cantidad
        /// de movimiento. Sigue activo después del primer golpe, por si la bala atraviesa la primera capa.
        /// </summary>
        private void SweepTargets()
        {
            if (_rb.isKinematic) return;

            Vector3 velocity = _rb.linearVelocity;
            float   speed    = velocity.magnitude;
            if (speed < MinSweepSpeed) return;

            Vector3 direction = velocity / speed;
            int count = UnityEngine.Physics.SphereCastNonAlloc(
                _rb.position, _col.radius, direction, _lookAheadHits, speed * Time.fixedDeltaTime);

            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _lookAheadHits[i];
                if (hit.distance <= 0f || !hit.collider.CompareTag("Target")) continue; // 0: ya se estaban tocando
                if (nearest < 0 || hit.distance < _lookAheadHits[nearest].distance) nearest = i;
            }
            if (nearest >= 0) Strike(_lookAheadHits[nearest], velocity, direction);
        }

        private void Strike(RaycastHit hit, Vector3 velocity, Vector3 direction)
        {
            Rigidbody box     = hit.rigidbody;
            float     closing = Vector3.Dot(box.GetPointVelocity(hit.point) - velocity, hit.normal);
            if (closing <= 0f) return; // la caja se aleja más rápido que la bala

            WarnOnce();

            float   reduced = _rb.mass * box.mass / (_rb.mass + box.mass);
            float   bounce  = Mathf.Min(Restitution, MaxBounceSpeed / closing);
            Vector3 impulse = hit.normal * ((1f + bounce) * closing * reduced);
            box.AddForceAtPosition(-impulse, hit.point, ForceMode.Impulse);

            _rb.position       += direction * hit.distance;
            _rb.linearVelocity  = velocity + impulse / _rb.mass;

            if (hit.collider.TryGetComponent(out TargetBox target)) target.NotifyHit();
            RegisterHit(hit.point, hit.normal, hit.collider.gameObject, closing, impulse.magnitude);
        }

        private void WarnOnce()
        {
            if (_targetsWarned) return;
            _targetsWarned = true;
            OnTargetAhead?.Invoke();
        }

        /// <summary>Contactos lentos y suelo (requisito académico: OnCollisionEnter).</summary>
        private void OnCollisionEnter(Collision collision)
        {
            if (!_flying) return;

            ContactPoint contact = collision.GetContact(0);
            if (collision.gameObject.CompareTag("Target"))
                RegisterHit(contact.point, contact.normal, collision.gameObject,
                    collision.relativeVelocity.magnitude, collision.impulse.magnitude);
            else if (collision.gameObject.CompareTag("Ground"))
                TriggerLanded(contact.point);
        }

        private void RegisterHit(Vector3 point, Vector3 normal, GameObject target, float speed, float impulse)
        {
            GrowToVisual(point, normal);
            if (!_flying) return;

            _flying = false;
            _path.Add(point);
            OnHit?.Invoke(point, _elapsedTime, target, speed, impulse);
        }

        /// <summary>
        /// Después del primer golpe la bala pasa a ocupar el tamaño que se ve. Así rebota y cae sin meterse
        /// en las cajas ni colarse por las ranuras.
        /// </summary>
        private void GrowToVisual(Vector3 point, Vector3 normal)
        {
            if (_touched || _visual == null) return;
            _touched     = true;
            _col.radius  = Mathf.Max(_col.radius, _visual.localScale.y * 0.5f);
            _rb.position = point + normal * (_col.radius + 0.01f);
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
