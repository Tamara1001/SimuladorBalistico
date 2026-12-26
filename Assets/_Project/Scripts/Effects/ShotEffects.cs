using BallisticSimulator.Camera;
using BallisticSimulator.Core;
using UnityEngine;

namespace BallisticSimulator.Effects
{
    /// <summary>
    /// Respuesta visual y sonora del disparo. Solo escucha eventos del SimulationManager:
    /// no cambia el resultado de la simulación.
    /// </summary>
    public class ShotEffects : MonoBehaviour
    {
        private const string MutedKey          = "audio-muted";
        private const float  WoodHitInterval   = 0.045f; // evita apilar cientos de golpes a la vez
        private const int    WoodHitVariants   = 4;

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
        [SerializeField] private AudioSource _audio;

        private AudioClip   _fireClip;
        private AudioClip   _thudClip;
        private AudioClip   _clickClip;
        private AudioClip   _successClip;
        private AudioClip[] _woodClips;

        private Vector3 _recoilRest;
        private float   _recoil;
        private float   _nextWoodHit;

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                AudioListener.volume = value ? 0f : 1f;
            }
        }

        public void PlayClick()   => _audio.PlayOneShot(_clickClip, 0.35f);
        public void PlaySuccess() => _audio.PlayOneShot(_successClip, 0.6f);

        private void Awake()
        {
            _fireClip    = ProceduralSounds.CannonFire();
            _thudClip    = ProceduralSounds.GroundThud();
            _clickClip   = ProceduralSounds.UiClick();
            _successClip = ProceduralSounds.Success();
            _woodClips   = new AudioClip[WoodHitVariants];
            for (int i = 0; i < WoodHitVariants; i++) _woodClips[i] = ProceduralSounds.WoodHit(i);

            _recoilRest          = _recoilRoot.localPosition;
            AudioListener.volume = Muted ? 0f : 1f;
        }

        private void Start()
        {
            var sim = SimulationManager.Instance;
            sim.OnFired              += HandleFired;
            sim.OnImpact             += HandleImpact;
            sim.OnBoxHitCountChanged += HandleBoxHit;
        }

        private void OnDestroy()
        {
            var sim = SimulationManager.Instance;
            if (sim == null) return;
            sim.OnFired              -= HandleFired;
            sim.OnImpact             -= HandleImpact;
            sim.OnBoxHitCountChanged -= HandleBoxHit;
        }

        private void Update()
        {
            _recoil = Mathf.MoveTowards(_recoil, 0f, _recoil * _recoilReturn * Time.deltaTime + 0.01f * Time.deltaTime);
            _recoilRoot.localPosition = _recoilRest + Vector3.left * _recoil;
        }

        private void HandleFired(Vector3 position, Vector3 direction)
        {
            if (SimulationManager.Instance.IsBatchRunning) return;

            _recoil = _recoilDistance;
            CameraShake.Add(0.55f);
            PlayAt(_muzzleSmoke, position, direction);
            PlayAt(_muzzleFlash, position, direction);
            _audio.PlayOneShot(_fireClip, 0.9f);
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
                PlayAt(_dust, position, Vector3.up);
            }
            else
            {
                PlayAt(_dust, position, Vector3.up);
                _audio.PlayOneShot(_thudClip, Mathf.Lerp(0.25f, 0.8f, nearness));
            }
        }

        private void HandleBoxHit(int count)
        {
            if (SimulationManager.Instance.IsBatchRunning || Time.unscaledTime < _nextWoodHit) return;

            _nextWoodHit = Time.unscaledTime + WoodHitInterval;
            _audio.PlayOneShot(_woodClips[Random.Range(0, WoodHitVariants)], Random.Range(0.25f, 0.5f));
        }

        private static void PlayAt(ParticleSystem system, Vector3 position, Vector3 direction)
        {
            system.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            system.Play(true);
        }
    }
}
