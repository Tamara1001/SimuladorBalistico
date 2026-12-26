using BallisticSimulator.Camera;
using BallisticSimulator.Core;
using BallisticSimulator.Data;
using BallisticSimulator.Targets;
using UnityEngine;

namespace BallisticSimulator.Effects
{
    /// <summary>
    /// Respuesta visual y sonora del disparo. Solo escucha eventos del SimulationManager:
    /// no cambia el resultado de la simulación.
    /// </summary>
    public class ShotEffects : MonoBehaviour
    {
        private const string SoundMutedKey   = "audio-muted";
        private const string MusicMutedKey   = "music-muted";
        private const float  WoodHitInterval = 0.045f; // evita apilar cientos de golpes a la vez
        private const float  TickInterval    = 0.05f;
        private const float  MusicVolume     = 0.32f;
        private const float  MusicDucked     = 0.16f;  // mientras suena el disparo
        private const int    CollapseBoxes   = 8;      // desde cuántas cajas suena a derrumbe

        [Header("Partículas")]
        [SerializeField] private ParticleSystem _muzzleSmoke;
        [SerializeField] private ParticleSystem _muzzleFlash;
        [SerializeField] private ParticleSystem _dust;
        [SerializeField] private ParticleSystem _splinters;

        [Header("Retroceso")]
        [Tooltip("Malla del cañón. No debe contener la boca, que marca la salida de la bala.")]
        [SerializeField] private Transform _recoilRoot;
        [SerializeField] private float     _recoilDistance = 0.45f;
        [SerializeField] private float     _recoilReturn   = 5f;

        [Header("Audio")]
        [SerializeField] private TargetSpawner _targets;
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioSource _music;
        [SerializeField] private AudioClip   _fireClip;
        [SerializeField] private AudioClip   _groundClip;
        [SerializeField] private AudioClip   _collapseClip;
        [SerializeField] private AudioClip   _clickClip;
        [SerializeField] private AudioClip   _tickClip;
        [SerializeField] private AudioClip   _appearClip;
        [SerializeField] private AudioClip   _successClip;
        [SerializeField] private AudioClip   _missClip;
        [SerializeField] private AudioClip[] _woodClips;

        private Vector3 _recoilRest;
        private float   _recoil;
        private float   _nextWoodHit;
        private float   _nextTick;
        private float   _duckUntil;

        /// <summary>Silencia los efectos. Se recuerda entre visitas.</summary>
        public bool SoundMuted
        {
            get => _audio.mute;
            set { _audio.mute = value; PlayerPrefs.SetInt(SoundMutedKey, value ? 1 : 0); }
        }

        /// <summary>Silencia la música. Se recuerda entre visitas.</summary>
        public bool MusicMuted
        {
            get => _music.mute;
            set { _music.mute = value; PlayerPrefs.SetInt(MusicMutedKey, value ? 1 : 0); }
        }

        public void PlayClick()   => _audio.PlayOneShot(_clickClip, 0.4f);
        public void PlaySuccess() => _audio.PlayOneShot(_successClip, 0.6f);

        /// <summary>Tic de regla al mover un control.</summary>
        public void PlayTick()
        {
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + TickInterval;
            _audio.PlayOneShot(_tickClip, 0.16f);
        }

        private void Awake()
        {
            _recoilRest   = _recoilRoot.localPosition;
            _audio.mute   = PlayerPrefs.GetInt(SoundMutedKey, 0) == 1;
            _music.mute   = PlayerPrefs.GetInt(MusicMutedKey, 0) == 1;
            _music.volume = MusicVolume;
        }

        private void Start()
        {
            var sim = SimulationManager.Instance;
            sim.OnFired              += HandleFired;
            sim.OnImpact             += HandleImpact;
            sim.OnBoxHitCountChanged += HandleBoxHit;
            sim.OnShotCompleted      += HandleCompleted;
            _targets.OnReappeared    += HandleReappeared;
        }

        private void OnDestroy()
        {
            var sim = SimulationManager.Instance;
            if (sim == null) return;
            sim.OnFired              -= HandleFired;
            sim.OnImpact             -= HandleImpact;
            sim.OnBoxHitCountChanged -= HandleBoxHit;
            sim.OnShotCompleted      -= HandleCompleted;
        }

        private void Update()
        {
            _recoil = Mathf.MoveTowards(_recoil, 0f, _recoil * _recoilReturn * Time.deltaTime + 0.01f * Time.deltaTime);
            _recoilRoot.localPosition = _recoilRest + Vector3.left * _recoil;

            float volume  = Time.unscaledTime < _duckUntil ? MusicDucked : MusicVolume;
            _music.volume = Mathf.MoveTowards(_music.volume, volume, 0.4f * Time.unscaledDeltaTime);
        }

        private void HandleFired(Vector3 position, Vector3 direction)
        {
            if (SimulationManager.Instance.IsBatchRunning) return;

            _recoil = _recoilDistance;
            CameraShake.Add(0.55f);
            PlayAt(_muzzleSmoke, position, direction);
            PlayAt(_muzzleFlash, position, direction);
            _audio.PlayOneShot(_fireClip, 0.95f);
            _duckUntil = Time.unscaledTime + 1.4f;
        }

        private void HandleImpact(Vector3 position, Vector3 velocity, bool hitBox)
        {
            if (SimulationManager.Instance.IsBatchRunning) return;

            float distance = Vector3.Distance(position, UnityEngine.Camera.main.transform.position);
            float nearness = Mathf.Clamp01(1f - distance / 180f);
            CameraShake.Add(0.5f * nearness);

            if (hitBox)
            {
                PlayAt(_splinters, position, -velocity.normalized + Vector3.up * 0.6f);
            }
            else
            {
                PlayAt(_dust, position, Vector3.up);
                _audio.PlayOneShot(_groundClip, Mathf.Lerp(0.3f, 0.85f, nearness));
            }
        }

        private void HandleBoxHit(int count)
        {
            if (SimulationManager.Instance.IsBatchRunning) return;
            if (count == CollapseBoxes) _audio.PlayOneShot(_collapseClip, 0.75f);
            if (Time.unscaledTime < _nextWoodHit) return;

            _nextWoodHit = Time.unscaledTime + WoodHitInterval;
            _audio.PlayOneShot(_woodClips[Random.Range(0, _woodClips.Length)], Random.Range(0.3f, 0.55f));
        }

        private void HandleCompleted(ShotData shot)
        {
            if (!SimulationManager.Instance.IsBatchRunning && !shot.ImpactHit) _audio.PlayOneShot(_missClip, 0.35f);
        }

        // Las cajas pesadas caen con un golpe más grave que las livianas.
        private void HandleReappeared(float boxMass)
        {
            float weight = Mathf.InverseLerp(Mathf.Log(0.1f), Mathf.Log(50f), Mathf.Log(boxMass));
            _audio.PlayOneShot(_appearClip, 0.4f);
            _audio.PlayOneShot(_woodClips[Mathf.RoundToInt((1f - weight) * (_woodClips.Length - 1))], Mathf.Lerp(0.2f, 0.6f, weight));
        }

        private static void PlayAt(ParticleSystem system, Vector3 position, Vector3 direction)
        {
            system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            system.Play(true);
        }
    }
}
