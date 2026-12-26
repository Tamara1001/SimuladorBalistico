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

        private static readonly int[] LabelDistances = { 10, 20, 30, 40, 50, 60, 80, 100, 120, 150 };

        [Header("Bruma")]
        [SerializeField] private Color _hazeColor = new Color(0.812f, 0.894f, 0.933f);
        [SerializeField] private float _hazeStart = 70f;
        [SerializeField] private float _hazeEnd   = 330f;
        [SerializeField, Range(0f, 1f)] private float _hazeMax = 1f;

        [Header("Distancias")]
        [Tooltip("Boca del cañón: desde ahí se cuentan los metros. Se corre un poco al cambiar el ángulo.")]
        [SerializeField] private Transform _rangeOrigin;
        [SerializeField] private Transform _cannonBase;
        [SerializeField] private Font      _labelFont;
        [SerializeField] private Material  _labelMaterial;
        [SerializeField] private Color     _labelColor  = new Color(0.153f, 0.188f, 0.290f);
        [SerializeField] private float     _labelOffset = -6f; // al costado de la línea, del lado de la cámara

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
            if (_labels != null) _labels.position = GroundOrigin;
        }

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
                label.transform.localPosition = new Vector3(distance, 0.02f, _labelOffset);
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
        }
    }
}
