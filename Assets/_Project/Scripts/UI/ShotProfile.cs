using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Perfil del tiro visto de costado, en metros: X es la distancia a la boca del cañón e Y la altura
    /// sobre el suelo. Las dos escalas son iguales mientras la curva entre; si no, se comprime la altura.
    /// </summary>
    [UxmlElement]
    public partial class ShotProfile : VisualElement
    {
        private const float MarginLeft   = 118f; // alcanza para alturas de dos cifras
        private const float DigitWidth   = 15f;
        private const float MarginRight  = 28f;
        private const float MarginTop    = 24f;
        private const float MarginBottom = 48f;
        private const float BarrelPixels = 46f;
        private const float MinCell      = 5f;   // por debajo, la pared se dibuja lisa
        private const float MaxOvershoot = 2.5f; // cuánto se muestra más allá de la pared en un tiro previsto

        private static readonly Color Ink      = new Color32(0x12, 0x26, 0x3F, 0xFF);
        private static readonly Color Grid     = new Color32(0xC3, 0xCF, 0xDA, 0xFF);
        private static readonly Color Forecast = new Color32(0x18, 0x49, 0xD6, 0xFF);
        private static readonly Color Shot     = new Color32(0xD9, 0x30, 0x1F, 0xFF);
        private static readonly Color Previous = new Color32(0x7E, 0x90, 0xA3, 0xFF);
        private static readonly Color HitCell  = new Color32(0xF6, 0xC9, 0xC3, 0xFF);

        private Vector2[] _curve;
        private Vector2[] _previous;
        private bool      _isForecast;
        private bool      _hit;
        private float     _angle;

        private float _wallDistance;
        private float _boxSize = 1f;
        private int   _rows;
        private int   _depth;

        // Escala vigente
        private float _marginLeft = MarginLeft;
        private float _xMax = 1f, _yMax = 1f, _scaleX = 1f, _scaleY = 1f, _stepX = 1f, _stepY = 1f;

        public ShotProfile()
        {
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Rescale());
        }

        public void SetWall(float distance, float boxSize, int rows, int depth)
        {
            _wallDistance = distance;
            _boxSize      = boxSize;
            _rows         = rows;
            _depth        = depth;
            Rescale();
        }

        public void ShowForecast(Vector2[] curve, Vector2[] previous, float angle) => Show(curve, previous, angle, true, false);

        public void ShowShot(Vector2[] curve, Vector2[] previous, float angle, bool hit) => Show(curve, previous, angle, false, hit);

        private void Show(Vector2[] curve, Vector2[] previous, float angle, bool isForecast, bool hit)
        {
            _curve      = curve;
            _previous   = previous;
            _angle      = angle;
            _isForecast = isForecast;
            _hit        = hit;
            Rescale();
        }

        // ── Escala ────────────────────────────────────────────────────────────────

        private float WallNear => _wallDistance - _boxSize * 0.5f;
        private float WallFar  => WallNear + _depth * _boxSize;

        private void Rescale(bool isRetry = false)
        {
            float width  = contentRect.width  - _marginLeft - MarginRight;
            float height = contentRect.height - MarginTop  - MarginBottom;
            if (_curve == null || float.IsNaN(width) || width <= 0f || height <= 0f) return;

            float end = _curve[_curve.Length - 1].x;
            if (_isForecast) end = Mathf.Min(end, WallFar * MaxOvershoot);
            _xMax = Mathf.Max(5f, WallFar * 1.12f, end * 1.05f);

            _yMax = _rows * _boxSize;
            foreach (Vector2 p in _curve) if (p.x <= _xMax) _yMax = Mathf.Max(_yMax, p.y);
            if (_previous != null && !_isForecast) // en la previsión manda la curva nueva
                foreach (Vector2 p in _previous) if (p.x <= _xMax) _yMax = Mathf.Max(_yMax, p.y);

            _scaleX = width / _xMax;
            _scaleY = Mathf.Min(_scaleX, height / _yMax);
            _yMax   = height / _scaleY;
            _stepX  = NiceStep(110f / _scaleX);
            _stepY  = NiceStep(44f / _scaleY);

            // Las alturas de muchas cifras necesitan más margen, y el margen cambia la escala.
            int   digits = Numbers.Of(Mathf.Floor(_yMax / _stepY) * _stepY, "0").Length;
            float margin = MarginLeft + Mathf.Max(0, digits - 2) * DigitWidth;
            if (margin > _marginLeft || (!isRetry && margin < _marginLeft))
            {
                _marginLeft = margin;
                Rescale(true);
                return;
            }

            PlaceLabels();
            MarkDirtyRepaint();
        }

        /// <summary>El menor 1, 2 o 5 × 10ⁿ que no baja de <paramref name="minimum"/>.</summary>
        private static float NiceStep(float minimum)
        {
            float power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(minimum)));
            foreach (float factor in new[] { 1f, 2f, 5f })
                if (power * factor >= minimum) return power * factor;
            return power * 10f;
        }

        private Vector2 ToPixels(Vector2 meters) => new Vector2(
            _marginLeft + meters.x * _scaleX,
            contentRect.height - MarginBottom - meters.y * _scaleY);

        private void PlaceLabels()
        {
            Clear();
            for (int i = 0; i * _stepX <= _xMax; i++)
                AddLabel("axis-x", ToPixels(new Vector2(i * _stepX, 0f)), Numbers.Of(i * _stepX, "0.##") + (i > 0 ? " m" : ""));
            for (int i = 0; i * _stepY <= _yMax; i++)
                AddLabel("axis-y", ToPixels(new Vector2(0f, i * _stepY)), Numbers.Of(i * _stepY, "0.##"));
        }

        private void AddLabel(string className, Vector2 position, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            label.style.left = position.x;
            label.style.top  = position.y;
            Add(label);
        }

        // ── Dibujo ────────────────────────────────────────────────────────────────

        private void Draw(MeshGenerationContext context)
        {
            if (_curve == null) return;
            Painter2D p = context.painter2D;

            DrawGrid(p);
            DrawWall(p);
            if (_previous != null) DrawDashed(p, _previous);
            DrawCannon(p);
            DrawCurve(p, _curve, _isForecast ? Forecast : Shot);
        }

        private void DrawGrid(Painter2D p)
        {
            p.strokeColor = Grid;
            for (int i = 1; i * _stepY <= _yMax; i++)
                Line(p, 1.5f, new Vector2(0f, i * _stepY), new Vector2(_xMax, i * _stepY));

            p.strokeColor = Ink;
            Line(p, 3f, Vector2.zero, new Vector2(_xMax, 0f));
            for (int i = 0; i * _stepX <= _xMax; i++)
            {
                Vector2 tick = ToPixels(new Vector2(i * _stepX, 0f));
                PixelLine(p, 3f, tick, tick + new Vector2(0f, 10f));
            }
        }

        private void DrawWall(Painter2D p)
        {
            if (_rows == 0 || _depth == 0) return;
            float height = _rows * _boxSize;

            Rect(p, new Vector2(WallNear, 0f), new Vector2(WallFar, height), Color.white);
            if (_hit)
            {
                float row = Mathf.Clamp(Mathf.Floor(_curve[_curve.Length - 1].y / _boxSize), 0, _rows - 1) * _boxSize;
                Rect(p, new Vector2(WallNear, row), new Vector2(WallNear + _boxSize, row + _boxSize), HitCell);
            }

            p.strokeColor = Ink;
            bool fine     = _boxSize * Mathf.Min(_scaleX, _scaleY) >= MinCell;
            int  rowStep  = fine ? 1 : _rows;
            int  cellStep = fine ? 1 : _depth;
            for (int r = 0; r <= _rows; r += rowStep)
                Line(p, 2.5f, new Vector2(WallNear, r * _boxSize), new Vector2(WallFar, r * _boxSize));
            for (int d = 0; d <= _depth; d += cellStep)
                Line(p, 2.5f, new Vector2(WallNear + d * _boxSize, 0f), new Vector2(WallNear + d * _boxSize, height));
        }

        private void DrawCannon(Painter2D p)
        {
            Vector2 muzzle    = ToPixels(_curve[0]);
            float   radians   = _angle * Mathf.Deg2Rad;
            var     direction = new Vector2(Mathf.Cos(radians) * _scaleX, -Mathf.Sin(radians) * _scaleY).normalized;
            Vector2 pivot     = muzzle - direction * BarrelPixels;
            float   ground    = ToPixels(Vector2.zero).y;
            pivot.y = Mathf.Min(pivot.y, ground - 6f);

            p.strokeColor = Ink;
            PixelLine(p, 6f, pivot, new Vector2(pivot.x - 15f, ground));
            PixelLine(p, 6f, pivot, new Vector2(pivot.x + 15f, ground));
            PixelLine(p, 11f, pivot, muzzle);
        }

        private void DrawCurve(Painter2D p, Vector2[] curve, Color color)
        {
            p.strokeColor = color;
            p.lineWidth   = 5f;
            p.lineJoin    = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(ToPixels(curve[0]));
            int last = 0;
            for (int i = 1; i < curve.Length && curve[i].x <= _xMax; i++)
            {
                p.LineTo(ToPixels(curve[i]));
                last = i;
            }
            p.Stroke();
            if (last < curve.Length - 1) return; // sigue fuera del gráfico

            p.fillColor = color;
            p.BeginPath();
            p.Arc(ToPixels(curve[last]), 9f, 0f, 360f);
            p.Fill();
        }

        private void DrawDashed(Painter2D p, Vector2[] curve)
        {
            const float dash = 10f, gap = 9f;
            p.strokeColor = Previous;
            p.lineWidth   = 4f;
            p.BeginPath();

            float   travelled = 0f;
            Vector2 from      = ToPixels(curve[0]);
            for (int i = 1; i < curve.Length && curve[i].x <= _xMax; i++)
            {
                Vector2 to     = ToPixels(curve[i]);
                bool    inside = curve[i].y <= _yMax;
                float   length = Vector2.Distance(from, to);
                for (float done = 0f; done < length;)
                {
                    float phase = travelled % (dash + gap);
                    bool  drawn = phase < dash;
                    float piece = Mathf.Min((drawn ? dash : dash + gap) - phase + 0.01f, length - done);
                    if (drawn && inside)
                    {
                        p.MoveTo(Vector2.Lerp(from, to, done / length));
                        p.LineTo(Vector2.Lerp(from, to, (done + piece) / length));
                    }
                    done      += piece;
                    travelled += piece;
                }
                from = to;
            }
            p.Stroke();
        }

        private void Rect(Painter2D p, Vector2 min, Vector2 max, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(ToPixels(min));
            p.LineTo(ToPixels(new Vector2(max.x, min.y)));
            p.LineTo(ToPixels(max));
            p.LineTo(ToPixels(new Vector2(min.x, max.y)));
            p.ClosePath();
            p.Fill();
        }

        private void Line(Painter2D p, float thickness, Vector2 from, Vector2 to) =>
            PixelLine(p, thickness, ToPixels(from), ToPixels(to));

        private static void PixelLine(Painter2D p, float thickness, Vector2 from, Vector2 to)
        {
            p.lineWidth = thickness;
            p.BeginPath();
            p.MoveTo(from);
            p.LineTo(to);
            p.Stroke();
        }
    }
}
