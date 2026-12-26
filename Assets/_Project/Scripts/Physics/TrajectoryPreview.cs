using System.Collections.Generic;
using UnityEngine;

namespace BallisticSimulator.Physics
{
    /// <summary>
    /// Dibuja la trayectoria prevista, el punto donde caería la bala y el recorrido del tiro anterior.
    /// Las líneas mantienen un grosor parejo en pantalla, así se leen igual a 5 m que a 200 m.
    /// </summary>
    public class TrajectoryPreview : MonoBehaviour
    {
        private const int   WidthKeys       = 10;
        private const int   MarkerSegments  = 40;
        private const float MarkerHeight    = 0.06f; // sobre el suelo, para que no titile
        private const float DashMeters      = 1.6f;

        private static readonly int DashId = Shader.PropertyToID("_Dash");

        [SerializeField] private LineRenderer _previewLine;
        [SerializeField] private LineRenderer _previousShotLine;
        [SerializeField] private LineRenderer _landingMarker;

        [Tooltip("Número de segmentos de la curva.")]
        [SerializeField, Range(30, 300)] private int _steps = 120;

        [Tooltip("Altura Y del suelo (world-space).")]
        [SerializeField] private float _groundY = 0f;

        [Tooltip("Grosor de línea, como fracción de la distancia a la cámara.")]
        [SerializeField] private float _screenWidth = 0.0045f;

        private Vector3[] _previewPoints;
        private Vector3[] _previousPoints;
        private MaterialPropertyBlock _properties;
        private readonly Keyframe[] _keys = new Keyframe[WidthKeys];

        /// <summary>Recalcula la trayectoria prevista y la muestra.</summary>
        public void UpdatePreview(Vector3 origin, float angleDeg, float v0, float gravity)
        {
            _previewPoints = BulletPhysics.ComputeTrajectoryPoints(origin, angleDeg, v0, gravity, _groundY, _steps);
            SetPoints(_previewLine, _previewPoints);
            SetDashLength();
            Show();
        }

        /// <summary>Deja marcado un recorrido para compararlo con el próximo tiro.</summary>
        public void SetPreviousShot(IReadOnlyList<Vector3> path)
        {
            if (path == null || path.Count < 2) return;

            // Con unos 200 puntos alcanza: un vuelo largo registra miles.
            int stride = Mathf.Max(1, path.Count / 200);
            var points = new List<Vector3>(path.Count / stride + 2);
            for (int i = 0; i < path.Count; i += stride) points.Add(path[i]);
            points.Add(path[path.Count - 1]);

            _previousPoints = points.ToArray();
            SetPoints(_previousShotLine, _previousPoints);
            _previousShotLine.enabled = true;
        }

        public void Hide() => SetPreviewVisible(false);

        public void Show() => SetPreviewVisible(true);

        private void Awake()
        {
            _previewLine.enabled      = false;
            _previousShotLine.enabled = false;
            _landingMarker.enabled    = false;
        }

        private void LateUpdate()
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;

            Vector3 eye = cam.transform.position;
            if (_previewLine.enabled) ApplyScreenWidth(_previewLine, _previewPoints, eye, 1f);
            if (_previousShotLine.enabled) ApplyScreenWidth(_previousShotLine, _previousPoints, eye, 0.6f);
            if (_landingMarker.enabled) UpdateMarker(eye);
        }

        private void SetPreviewVisible(bool visible)
        {
            bool show = visible && _previewPoints != null;
            _previewLine.enabled   = show;
            _landingMarker.enabled = show;
        }

        // La textura de la línea va de 0 a 1 en todo su largo: pasar los metros a esa escala.
        private void SetDashLength()
        {
            float length = 0f;
            for (int i = 1; i < _previewPoints.Length; i++)
                length += Vector3.Distance(_previewPoints[i - 1], _previewPoints[i]);

            _properties ??= new MaterialPropertyBlock();
            _properties.SetFloat(DashId, DashMeters / Mathf.Max(length, DashMeters));
            _previewLine.SetPropertyBlock(_properties);
        }

        private static void SetPoints(LineRenderer line, Vector3[] points)
        {
            line.positionCount = points.Length;
            line.SetPositions(points);
        }

        private void ApplyScreenWidth(LineRenderer line, Vector3[] points, Vector3 eye, float scale)
        {
            for (int i = 0; i < WidthKeys; i++)
            {
                float t     = i / (WidthKeys - 1f);
                int   index = Mathf.RoundToInt(t * (points.Length - 1));
                _keys[i] = new Keyframe(t, Vector3.Distance(eye, points[index]) * _screenWidth * scale);
            }

            line.widthCurve = new AnimationCurve(_keys);
        }

        private void UpdateMarker(Vector3 eye)
        {
            Vector3 landing  = _previewPoints[_previewPoints.Length - 1];
            float   distance = Vector3.Distance(eye, landing);
            float   radius   = Mathf.Clamp(distance * 0.022f, 0.5f, 12f);

            _landingMarker.positionCount   = MarkerSegments;
            _landingMarker.widthMultiplier = distance * _screenWidth;
            for (int i = 0; i < MarkerSegments; i++)
            {
                float a = i * Mathf.PI * 2f / MarkerSegments;
                _landingMarker.SetPosition(i, new Vector3(
                    landing.x + Mathf.Cos(a) * radius, _groundY + MarkerHeight, landing.z + Mathf.Sin(a) * radius));
            }
        }
    }
}
