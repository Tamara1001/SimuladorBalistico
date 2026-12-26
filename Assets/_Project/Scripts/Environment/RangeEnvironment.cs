using UnityEngine;

namespace BallisticSimulator.Environment
{
    /// <summary>
    /// Valores que comparten los shaders del campo de tiro (la bruma y el punto desde el que se miden
    /// los metros) y los números de distancia pintados en el piso.
    /// </summary>
    [ExecuteAlways]
    public class RangeEnvironment : MonoBehaviour
    {
        private static readonly int HazeColorId      = Shader.PropertyToID("_HazeColor");
        private static readonly int HazeRangeId      = Shader.PropertyToID("_HazeRange");
        private static readonly int RangeOriginId    = Shader.PropertyToID("_RangeOrigin");
        private static readonly int CannonPositionId = Shader.PropertyToID("_CannonPosition");
        private static readonly int LaneId           = Shader.PropertyToID("_RangeLane");

        private const float NarrowHalfWidth = 4.5f; // medio ancho junto al cañón, en metros
        private const float WallMargin      = 1.6f; // aire a cada lado de la pared
        private const float WidenFrom       = 4f;   // desde dónde puede empezar a ensancharse
        private const float LaneSpeed       = 5f;

        private static readonly int[] LabelDistances = { 10, 20, 30, 40, 50, 60, 80, 100, 120, 150 };

        [Header("Bruma")]
        [SerializeField] private Color _hazeColor = new Color(0.812f, 0.894f, 0.933f);
        [SerializeField] private float _hazeStart = 70f;
        [SerializeField] private float _hazeEnd   = 330f;
        [SerializeField, Range(0f, 1f)] private float _hazeMax = 1f;

        [Header("Distancias")]
        [Tooltip("Eje del cañón: desde ahí se cuentan los metros.")]
        [SerializeField] private Transform _rangeOrigin;
        [SerializeField] private Transform _cannonBase;
        [SerializeField] private Font      _labelFont;
        [SerializeField] private Material  _labelMaterial;
        [SerializeField] private Color     _labelColor  = new Color(0.153f, 0.188f, 0.290f);
        [SerializeField] private float     _labelGap    = 1.5f; // al costado de la línea, del lado de la cámara

        // Medio ancho junto al cañón, medio ancho en la pared y tramo en el que pasa de uno al otro.
        private static Vector4 _lane = new Vector4(NarrowHalfWidth, NarrowHalfWidth, WidenFrom, WidenFrom + 6f);
        private Vector4 _laneTarget  = _lane;

        private Transform _labels;
        private Material  _labelInstance;

        private void OnEnable() => Apply();

        private void OnValidate() => Apply();

        private void Start()
        {
            if (Application.isPlaying) CreateLabels();
        }

        private void LateUpdate()
        {
            ApplyOrigin();
            if (!Application.isPlaying || !LaneChanging) return;

            _lane = Vector4.Lerp(_lane, _laneTarget, 1f - Mathf.Exp(-LaneSpeed * Time.unscaledDeltaTime));
            if ((_lane - _laneTarget).sqrMagnitude < 0.0001f) _lane = _laneTarget;
            Shader.SetGlobalVector(LaneId, _lane);
            PlaceLabels();
        }

        private bool LaneChanging => _lane != _laneTarget;

        /// <summary>
        /// Ensancha el campo para que la pared entre entera. Junto al cañón queda angosto: así no se
        /// mete en la estación.
        /// </summary>
        public void FitLane(float wallWidth, float wallDistance, float boxSize)
        {
            float half = Mathf.Max(NarrowHalfWidth, wallWidth * 0.5f + WallMargin);
            float end  = Mathf.Max(WidenFrom + 1f, wallDistance - boxSize * 0.5f - 1.5f);
            _laneTarget = new Vector4(NarrowHalfWidth, half, Mathf.Max(WidenFrom, end - half * 1.6f), end);
        }

        /// <summary>Medio ancho del campo a cierta distancia del cañón. Es la misma cuenta que hace el shader.</summary>
        public static float LaneHalfWidth(float distance) =>
            Mathf.Lerp(_lane.x, _lane.y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_lane.z, _lane.w, distance)));

        private void OnDestroy()
        {
            if (_labelInstance != null) Destroy(_labelInstance);
        }

        private Vector3 GroundOrigin => new Vector3(_rangeOrigin.position.x, 0f, _rangeOrigin.position.z);

        /// <summary>Publica los valores a los shaders.</summary>
        public void Apply()
        {
            // SetGlobalVector no convierte espacio de color, y los shaders trabajan en lineal.
            Shader.SetGlobalVector(HazeColorId, _hazeColor.linear);
            Shader.SetGlobalVector(HazeRangeId, new Vector4(_hazeStart, _hazeEnd, _hazeMax, 0f));
            if (!Application.isPlaying) _lane = new Vector4(NarrowHalfWidth, NarrowHalfWidth, WidenFrom, WidenFrom + 6f);
            Shader.SetGlobalVector(LaneId, _lane);
            ApplyOrigin();
        }

        private void ApplyOrigin()
        {
            if (_rangeOrigin != null) Shader.SetGlobalVector(RangeOriginId, _rangeOrigin.position);
            if (_cannonBase  != null) Shader.SetGlobalVector(CannonPositionId, _cannonBase.position);
        }

        private void CreateLabels()
        {
            _labels = new GameObject("DistanceLabels").transform;
            _labels.SetParent(transform, false);

            _labelInstance = new Material(_labelMaterial) { mainTexture = _labelFont.material.mainTexture };

            foreach (int distance in LabelDistances)
            {
                var label = new GameObject($"{distance} m").AddComponent<TextMesh>();
                label.transform.SetParent(_labels, false);
                label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // acostado, se lee desde el costado

                label.text          = $"{distance} m";
                label.font          = _labelFont;
                label.fontSize      = 96;
                label.characterSize = 0.14f * (1f + distance / 60f); // más grande cuanto más lejos
                label.anchor        = TextAnchor.MiddleCenter;
                label.color         = _labelColor;

                var labelRenderer = label.GetComponent<MeshRenderer>();
                labelRenderer.sharedMaterial    = _labelInstance;
                labelRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            _labels.position = GroundOrigin;
            PlaceLabels();
        }

        private void PlaceLabels()
        {
            for (int i = 0; _labels != null && i < _labels.childCount; i++)
                _labels.GetChild(i).localPosition = new Vector3(
                    LabelDistances[i], 0.02f, -LaneHalfWidth(LabelDistances[i]) - _labelGap);
        }
    }
}
