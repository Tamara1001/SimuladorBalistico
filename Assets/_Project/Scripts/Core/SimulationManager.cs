using System;
using System.Collections;
using BallisticSimulator.Camera;
using BallisticSimulator.Data;
using BallisticSimulator.Data.Persistence;
using BallisticSimulator.Physics;
using BallisticSimulator.Targets;
using UnityEngine;

namespace BallisticSimulator.Core
{
    /// <summary>
    /// Controller central del simulador (MVC).
    /// Coordina: disparo, reset, recolección de datos y batch testing.
    ///
    /// MVC: este es el CONTROLLER.
    ///   - Posee el MODEL (BallisticParameters _params).
    ///   - Recibe acciones de la VIEW (SidePanelUI) a través de métodos públicos.
    ///   - Nunca escribe en la UI directamente; notifica cambios via eventos.
    /// </summary>
    public class SimulationManager : MonoBehaviour
    {
        // ── Singleton ────────────────────────────────────────────────────────────
        public static SimulationManager Instance { get; private set; }

        // ── Referencias de escena (asignar en Inspector o via Editor Tool) ────────
        [Header("Componentes de escena")]
        [SerializeField] private BulletController  _bulletController;
        [SerializeField] private TrajectoryPreview _trajectoryPreview;
        [SerializeField] private TargetSpawner     _targetSpawner;
        [SerializeField] private Transform         _muzzleTransform;
        [SerializeField] private Transform         _gunBaseTransform;

        [Header("Cámara PiP")]
        [SerializeField] private BulletPiPCamera _pipCamera;

        [Header("Persistencia en Nube (opcional)")]
        [SerializeField] private SimulationRepository _repository;

        // ── MODEL: parámetros activos de la simulación ────────────────────────────
        // Accesible desde el Inspector para depuración; solo el Controller lo muta.
        [Header("Parámetros actuales (Model)")]
        [SerializeField] private BallisticParameters _params = new BallisticParameters();

        // Propiedad de solo lectura para que la View pueda leer el estado si necesita
        public BallisticParameters Params => _params;

        /// <summary>Disparos de la sesión actual, del más viejo al más nuevo.</summary>
        public System.Collections.Generic.IReadOnlyList<ShotData> Shots => _session.Shots;

        /// <summary>Recorrido real de la última bala disparada.</summary>
        public System.Collections.Generic.IReadOnlyList<Vector3> LastPath => _bulletController.Path;

        /// <summary>La bala, para mostrar sus datos en vuelo.</summary>
        public BulletController Bullet => _bulletController;

        /// <summary>
        /// Eje sobre el que gira el cañón. Las distancias se miden desde ahí, porque la boca se corre
        /// al cambiar el ángulo.
        /// </summary>
        public float CannonX => _muzzleTransform.parent.position.x;

        /// <summary>Boca del cañón: metros por delante del eje y altura sobre el suelo.</summary>
        public Vector2 Muzzle => new Vector2(_muzzleTransform.position.x - CannonX, _muzzleTransform.position.y);

        // ── Sesión activa ─────────────────────────────────────────────────────────
        private SessionData _session;
        private ShotData    _currentShot;
        private int         _boxesHitThisShot;

        // ── Batch ─────────────────────────────────────────────────────────────────
        private const float BatchTimeScale = 20f;
        public  const int   MaxBatchShots  = 200;

        private bool _batchMode;
        private bool _batchShotComplete;

        // ── Tiempo ────────────────────────────────────────────────────────────────
        private const float SlowMotionFactor  = 0.2f;
        private const float SlowMotionSeconds = 1.1f; // tiempo real

        private float     _slowMotionUntil;
        private bool      _stepping;
        private Coroutine _impactCoroutine;
        private Action    _finalizePendingImpact;

        public bool IsBatchRunning => _batchMode;

        /// <summary>Si está activo, el impacto contra la pared se ve en cámara lenta.</summary>
        public bool SlowMotionOnImpact { get; set; } = true;

        // ── Eventos ───────────────────────────────────────────────────────────────
        /// <summary>Se dispara al salir la bala. Parámetros: posición y dirección de la boca.</summary>
        public event Action<Vector3, Vector3> OnFired;

        /// <summary>Se dispara en el primer contacto. Parámetros: posición, velocidad y si fue contra una caja.</summary>
        public event Action<Vector3, Vector3, bool> OnImpact;

        /// <summary>Se dispara al completarse un disparo (landed o hit).</summary>
        public event Action<ShotData> OnShotCompleted;

        // ── Unity ────────────────────────────────────────────────────────────────
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _session = new SessionData();
        }

        private void Start()
        {
            if (_bulletController != null)
            {
                _bulletController.OnLanded += HandleLanded;
                _bulletController.OnHit    += HandleHit;
                _bulletController.OnTargetAhead += HandleTargetAhead;
            }
            RefreshPreview();
        }

        private void OnDestroy()
        {
            if (_bulletController != null)
            {
                _bulletController.OnLanded -= HandleLanded;
                _bulletController.OnHit    -= HandleHit;
                _bulletController.OnTargetAhead -= HandleTargetAhead;
            }
            Time.timeScale = 1f;
        }

        // Único lugar que escribe Time.timeScale, para que ningún modo pise al otro.
        private void Update()
        {
            var state = GameStateManager.Instance;
            if (state != null && state.IsPaused)
                Time.timeScale = _stepping ? 1f : 0f;
            else if (_batchMode)
                Time.timeScale = BatchTimeScale;
            else
                Time.timeScale = Mathf.Max(0.05f, _params.TimeScale) *
                                 (Time.unscaledTime < _slowMotionUntil ? SlowMotionFactor : 1f);
        }

        // ── API pública — acciones (Controller recibe intenciones de la View) ─────

        /// <summary>Recalcula y muestra el preview de trayectoria. Solo actúa en estado Setup.</summary>
        public void RefreshPreview()
        {
            AimCannon();

            if (_trajectoryPreview == null || _muzzleTransform == null) return;
            if (GameStateManager.Instance != null && !GameStateManager.Instance.IsSetup) return;

            _trajectoryPreview.UpdatePreview(
                _muzzleTransform.position,
                _params.AngleDegrees,
                _params.InitialVelocity,
                _params.Gravity);
        }

        /// <summary>Orienta el modelo del cañón según el ángulo actual.</summary>
        private void AimCannon()
        {
            if (_gunBaseTransform == null) return;

            Transform pivot = _gunBaseTransform.name == "CannonPivot"
                ? _gunBaseTransform
                : _gunBaseTransform.Find("CannonPivot");

            (pivot != null ? pivot : _gunBaseTransform).localRotation =
                Quaternion.Euler(0f, 0f, _params.AngleDegrees);
        }

        /// <summary>
        /// Dispara la bala. Si el tiro anterior ya terminó, primero rearma la escena.
        /// </summary>
        public void Fire()
        {
            var state = GameStateManager.Instance;
            if (state != null && state.IsFinished) Reset();
            if (state != null && !state.IsSetup) return;
            LaunchInternal();
        }

        /// <summary>Resetea la escena: bala, targets y preview.</summary>
        public void Reset()
        {
            if (_batchMode)
            {
                StopCoroutine(_batchCoroutine);
                EndBatch();
            }

            // Si la bala ya había impactado, registrar el tiro antes de rearmar la escena.
            FinalizePendingImpact();
            _currentShot     = null;
            _slowMotionUntil = 0f;

            if (_bulletController != null)
                _bulletController.gameObject.SetActive(false);

            _pipCamera?.Deactivate();
            if (GameStateManager.Instance != null && !GameStateManager.Instance.IsSetup)
            {
                _targetSpawner?.Reappear();
                GameStateManager.Instance.SetState(GameStateManager.SimState.Setup);
            }

            RefreshPreview();
        }

        /// <summary>Alterna pausa / reanuda la simulación.</summary>
        public void TogglePause()
        {
            // Alcanza con detener el tiempo (ver Update): así la bala conserva su velocidad.
            var state = GameStateManager.Instance;
            if (state.IsFiring)
                state.SetState(GameStateManager.SimState.Paused);
            else if (state.IsPaused)
                state.SetState(GameStateManager.SimState.Firing);
        }

        /// <summary>Avanza un paso de física cuando está en pausa.</summary>
        public void StepFrame()
        {
            if (!GameStateManager.Instance.IsPaused || _stepping) return;
            StartCoroutine(StepRoutine());
        }

        private IEnumerator StepRoutine()
        {
            _stepping      = true;
            Time.timeScale = 1f;
            yield return new WaitForFixedUpdate();
            _stepping = false;
            if (GameStateManager.Instance.IsPaused) Time.timeScale = 0f;
        }

        public event Action<int> OnBoxHitCountChanged;

        /// <summary>Notifica que una caja fue golpeada (llamado por TargetBox.ReceiveHit o cadena de impactos).</summary>
        public void RegisterBoxHit()
        {
            _boxesHitThisShot++;
            OnBoxHitCountChanged?.Invoke(_boxesHitThisShot);
        }

        /// <summary>Exporta la sesión actual a CSV. Devuelve el nombre del archivo, o null si no hay disparos.</summary>
        public string ExportSession()
        {
            return CSVExporter.Export(_session);
        }

        // ── Persistencia en Nube ───────────────────────────────────────────────────

        /// <summary>
        /// Se dispara al terminar una operación de nube.
        /// bool = true si fue exitosa, false si hubo error.
        /// </summary>
        public event Action<bool> OnCloudOperationCompleted;

        /// <summary>
        /// Guarda los parámetros actuales y el historial de la sesión en Cloud Save.
        /// async void es intencional: es llamado desde un botón de UI (callback de Unity).
        /// </summary>
        public async void SaveToCloud()
        {
            if (_repository == null)
            {
                Debug.LogWarning("[Sim] SaveToCloud: no hay Repository asignado en el Inspector.");
                OnCloudOperationCompleted?.Invoke(false);
                return;
            }

            try
            {
                await _repository.SaveParametersAsync(_params);
                await _repository.SaveShotHistoryAsync(_session.Shots);
                Debug.Log("[Sim] Guardado en nube completado.");
                OnCloudOperationCompleted?.Invoke(true);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Sim] Error al guardar en nube.");
                Debug.LogException(ex);
                OnCloudOperationCompleted?.Invoke(false);
            }
        }

        /// <summary>
        /// Carga los parámetros guardados desde Cloud Save y los aplica al Model.
        /// Dispara OnCloudOperationCompleted para que la View actualice sus controles.
        /// async void es intencional: es llamado desde un botón de UI (callback de Unity).
        /// </summary>
        public async void LoadFromCloud()
        {
            if (_repository == null)
            {
                Debug.LogWarning("[Sim] LoadFromCloud: no hay Repository asignado en el Inspector.");
                OnCloudOperationCompleted?.Invoke(false);
                return;
            }

            try
            {
                BallisticParameters loaded = await _repository.LoadParametersAsync();

                if (loaded == null)
                {
                    Debug.Log("[Sim] LoadFromCloud: no hay datos en la nube todavía.");
                    OnCloudOperationCompleted?.Invoke(false);
                    return;
                }

                // Aplicar al Model usando los setters existentes (mantiene RefreshPreview y notificaciones)
                SetAngle(loaded.AngleDegrees);
                SetVelocity(loaded.InitialVelocity);
                SetMass(loaded.BulletMassG);
                SetRadius(loaded.BulletRadiusMm);
                SetGravity(loaded.Gravity);
                SetTimeScale(loaded.TimeScale);
                SetPresetName(loaded.PresetName);

                Debug.Log("[Sim] Parámetros cargados desde nube y aplicados al Model.");
                OnCloudOperationCompleted?.Invoke(true);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Sim] Error al cargar desde nube.");
                Debug.LogException(ex);
                OnCloudOperationCompleted?.Invoke(false);
            }
        }

        /// <summary>
        /// Recupera el historial guardado en la nube.
        /// </summary>
        public async System.Threading.Tasks.Task<System.Collections.Generic.List<ShotData>> LoadHistoryFromCloudAsync()
        {
            if (_repository == null) return null;
            try
            {
                return await _repository.LoadShotHistoryAsync();
            }
            catch
            {
                return null;
            }
        }

        // ── Setters del Model (la View llama estos, nunca escribe _params directo) ─

        /// <summary>Establece el ángulo de disparo y refresca el preview.</summary>
        public void SetAngle(float degrees)
        {
            _params.AngleDegrees = degrees;
            RefreshPreview();
        }

        /// <summary>Establece la velocidad inicial y refresca el preview.</summary>
        public void SetVelocity(float metersPerSecond)
        {
            _params.InitialVelocity = metersPerSecond;
            RefreshPreview();
        }

        /// <summary>Establece la masa de la bala en gramos.</summary>
        public void SetMass(float grams) => _params.BulletMassG = grams;

        /// <summary>Establece el radio de la bala en milímetros.</summary>
        public void SetRadius(float mm) => _params.BulletRadiusMm = mm;

        /// <summary>Establece la gravedad y refresca el preview.</summary>
        public void SetGravity(float gravity)
        {
            _params.Gravity = gravity;
            RefreshPreview();
        }

        /// <summary>Establece el multiplicador de velocidad de simulación.</summary>
        public void SetTimeScale(float scale) 
        {
            _params.TimeScale = scale;
        }

        /// <summary>
        /// Aplica un preset de munición completo al Model.
        /// Actualiza velocidad, masa, radio y nombre de preset de una sola vez.
        /// </summary>
        public void ApplyPreset(BulletPreset preset)
        {
            if (preset == null) return;
            _params.InitialVelocity = preset.MuzzleVelocity;
            _params.BulletMassG     = preset.MassGrams;
            _params.BulletRadiusMm  = preset.RadiusMm;
            _params.PresetName      = preset.PresetName;
            RefreshPreview();
        }

        /// <summary>Marca el preset como personalizado (cuando el usuario modifica manualmente).</summary>
        public void SetPresetName(string name) => _params.PresetName = name;

        // ── Batch Testing ─────────────────────────────────────────────────────────

        private Coroutine _batchCoroutine;

        public void StartBatchTest(
            float angleMin, float angleMax, float angleStep,
            float velMin,   float velMax,   float velStep,
            Action<int, int> onProgress = null)
        {
            if (_batchMode) return;
            Reset();
            _batchCoroutine = StartCoroutine(RunBatch(angleMin, angleMax, angleStep, velMin, velMax, velStep, onProgress));
        }

        /// <summary>Cantidad de valores que recorre un rango del lote, extremos incluidos.</summary>
        public static int CountSteps(float min, float max, float step)
        {
            if (max < min) return 0;
            return Mathf.FloorToInt((max - min) / Mathf.Max(0.1f, step) + 0.001f) + 1;
        }

        /// <summary>Tira con un ángulo y una velocidad puntuales, por ejemplo los de un tiro del lote.</summary>
        public void SetShot(float degrees, float metersPerSecond)
        {
            _params.InitialVelocity = metersPerSecond;
            SetAngle(degrees);
        }

        /// <summary>
        /// Lanza un batch test iterando sobre rangos de ángulo y velocidad.
        /// Llamado desde StartBatchTest via coroutine.
        /// </summary>
        private IEnumerator RunBatch(
            float angleMin, float angleMax, float angleStep,
            float velMin,   float velMax,   float velStep,
            Action<int, int> onProgress = null)
        {
            _batchMode           = true;
            _batchSavedAngle     = _params.AngleDegrees;
            _batchSavedVelocity  = _params.InitialVelocity;
            _trajectoryPreview?.Hide();
            GameStateManager.Instance.SetState(GameStateManager.SimState.BatchRunning);

            int angles     = CountSteps(angleMin, angleMax, angleStep);
            int velocities = CountSteps(velMin, velMax, velStep);
            int total      = Mathf.Min(angles * velocities, MaxBatchShots);

            for (int i = 0; i < total; i++)
            {
                _params.AngleDegrees    = angleMin + (i / velocities) * Mathf.Max(0.1f, angleStep);
                _params.InitialVelocity = velMin   + (i % velocities) * Mathf.Max(0.1f, velStep);
                AimCannon();

                _batchShotComplete = false;
                _targetSpawner?.PlaceAll();
                LaunchInternal();

                yield return new WaitUntil(() => _batchShotComplete);

                onProgress?.Invoke(i + 1, total);
                yield return null;
            }

            EndBatch();
            _targetSpawner?.Reappear();
            GameStateManager.Instance.SetState(GameStateManager.SimState.Setup);
            RefreshPreview();
            OnBatchCompleted?.Invoke(total);
        }

        /// <summary>Se dispara al terminar un lote completo. Parámetro: cantidad de disparos.</summary>
        public event Action<int> OnBatchCompleted;

        private float _batchSavedAngle;
        private float _batchSavedVelocity;

        private void EndBatch()
        {
            _batchMode              = false;
            _batchCoroutine         = null;
            _params.AngleDegrees    = _batchSavedAngle;
            _params.InitialVelocity = _batchSavedVelocity;
            AimCannon(); // antes de avisar el estado: la UI lee la altura de la boca
        }

        // ── Callbacks de la bala ──────────────────────────────────────────────────
        private void HandleTargetAhead() => _targetSpawner?.UnfreezeAll();

        private void HandleLanded(Vector3 pos, float time)
        {
            OnImpact?.Invoke(pos, ImpactVelocity(time), false);
            CompleteShot(pos, time, hit: false, 0f, 0f);
        }

        private void HandleHit(Vector3 pos, float time, GameObject target, float relVel, float impulse)
        {
            if (SlowMotionOnImpact) _slowMotionUntil = Time.unscaledTime + SlowMotionSeconds;
            OnImpact?.Invoke(pos, ImpactVelocity(time), true);
            _finalizePendingImpact = () => CompleteShot(pos, time, hit: true, relVel, impulse);
            _impactCoroutine       = StartCoroutine(WaitForCollapse());
        }

        private Vector3 ImpactVelocity(float time) =>
            BulletPhysics.Velocity(_params.AngleDegrees, _params.InitialVelocity, _params.Gravity, time);

        /// <summary>Deja que la estructura caiga antes de contar las cajas afectadas.</summary>
        private IEnumerator WaitForCollapse()
        {
            yield return new WaitForSeconds(_params.PostImpactWaitSeconds);
            _impactCoroutine = null;
            FinalizePendingImpact();
        }

        private void FinalizePendingImpact()
        {
            if (_impactCoroutine != null)
            {
                StopCoroutine(_impactCoroutine);
                _impactCoroutine = null;
            }

            Action finalize = _finalizePendingImpact;
            _finalizePendingImpact = null;
            finalize?.Invoke();
        }

        private void CompleteShot(Vector3 pos, float time, bool hit, float relVel, float impulse)
        {
            FinalizeShot(pos, time, hit, relVel, impulse);
            _batchShotComplete = true;

            if (_batchMode)
                _bulletController.gameObject.SetActive(false);
            else
            {
                _trajectoryPreview?.SetPreviousShot(_bulletController.Path);
                GameStateManager.Instance?.SetState(GameStateManager.SimState.Finished);
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────────

        private void LaunchInternal()
        {
            if (_bulletController == null || _muzzleTransform == null) return;

            _targetSpawner?.FinishMoving(); // si se dispara mientras la pared se arma
            _boxesHitThisShot = 0;
            _currentShot      = BuildShotData();

            _bulletController.Origin          = _muzzleTransform.position;
            _bulletController.AngleDegrees    = _params.AngleDegrees;
            _bulletController.InitialVelocity = _params.InitialVelocity;
            _bulletController.BulletRadiusMm  = _params.BulletRadiusMm;
            _bulletController.BulletMassG     = _params.BulletMassG; // <-- IMPORTANTE: Pasar la masa
            _bulletController.Gravity         = _params.Gravity;
            
            // Mover la bala ANTES de encenderla garantiza que el TrailRenderer no dibuje desde (0,0,0)
            _bulletController.transform.position = _muzzleTransform.position;
            _bulletController.gameObject.SetActive(true);
            
            _bulletController.Launch(0f);

            if (!_batchMode) _pipCamera?.Activate(_bulletController.transform);

            _trajectoryPreview?.Hide();
            if (GameStateManager.Instance != null && !_batchMode)
                GameStateManager.Instance.SetState(GameStateManager.SimState.Firing);

            OnFired?.Invoke(_muzzleTransform.position, BulletPhysics.Velocity(_params.AngleDegrees, 1f, 0f, 0f));
        }

        private void FinalizeShot(Vector3 impactPos, float time, bool hit, float relVel, float impulse)
        {
            if (_currentShot == null) return;

            _currentShot.ImpactHit         = hit;
            _currentShot.ImpactX           = impactPos.x;
            _currentShot.ImpactY           = impactPos.y - (_muzzleTransform != null ? _muzzleTransform.position.y : 0f); // Relativo al cañón (Y=0)
            _currentShot.ImpactZ           = impactPos.z;
            _currentShot.FlightTimeSeconds = time;
            _currentShot.MaxHeightM        = _bulletController?.MaxHeightReached ?? 0f; // MaxHeight ya era relativo al Origin
            _currentShot.BoxesHit          = _boxesHitThisShot;
            _currentShot.BoxesDown         = hit && _targetSpawner != null ? _targetSpawner.CountDown() : 0;
            _currentShot.RelativeVelocity  = relVel;
            _currentShot.CollisionImpulse  = impulse;
            _currentShot.Timestamp         = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            // Desde el eje del cañón, igual que la distancia a la pared.
            Vector3 axis = _muzzleTransform.parent.position;
            _currentShot.RangeM = Vector2.Distance(new Vector2(axis.x, axis.z), new Vector2(impactPos.x, impactPos.z));

            _session.AddShot(_currentShot);
            DatabaseManager.Instance?.InsertShot(_currentShot);
            OnShotCompleted?.Invoke(_currentShot);

            Debug.Log($"[Sim] Disparo #{_currentShot.ShotId} | " +
                      $"Impacto={hit} | Rango={_currentShot.RangeM:F1}m | " +
                      $"AltMax={_currentShot.MaxHeightM:F1}m | T={time:F2}s | VelRel={relVel:F1}m/s | Impulso={impulse:F1}Ns");

            // Requerimiento de consigna: "Al finalizar cada disparo, guardar en UGS"
            if (!_batchMode && _repository != null)
            {
                _ = _repository.AddToHistoryAsync(_currentShot);
            }
        }

        private ShotData BuildShotData()
        {
            var cfg = _targetSpawner?.Config ?? new TargetGridConfig();
            return new ShotData
            {
                PresetName      = _params.PresetName,
                AngleDegrees    = _params.AngleDegrees,
                InitialVelocity = _params.InitialVelocity,
                BulletMassGrams = _params.BulletMassG,
                BulletRadiusMm  = _params.BulletRadiusMm,
                Gravity         = _params.Gravity,
                BoxCount        = cfg.TotalBoxes,
                BoxSizeM        = cfg.BoxSize,
                BoxMassKg       = cfg.BoxMass,
                BoxDistanceM    = cfg.Distance,
                GridRows        = cfg.Rows,
                GridColumns     = cfg.Columns,
            };
        }
    }
}
