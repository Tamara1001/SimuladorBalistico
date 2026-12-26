using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Perfil del tiro visto de costado, en metros: X es la distancia al cañón e Y la altura sobre el suelo.
    /// Las dos escalas son iguales mientras la curva entre; si no, se comprime la altura. Al pasar el
    /// puntero muestra la distancia y la altura en ese lugar.
    /// </summary>
    [UxmlElement]
    public partial class ShotProfile : VisualElement
    {
        private const float MarginLeft   = 78f; // alcanza para alturas de dos cifras y el trípode del cañón
        private const float DigitWidth   = 11f;
        private const float MarginRight  = 24f;
        private const float MarginTop    = 26f;
        private const float MarginBottom = 32f;
        private const float BarrelPixels = 44f;
        private const float LegPixels    = 15f;
        private const float MinCell      = 5f;   // por debajo, la pared se dibuja lisa
        private const float CrossedCell  = 13f;  // desde acá entran las tablas cruzadas de cada caja
        private const float MaxBatchRise = 3f;   // en un lote, los tiros muy altos se recortan a tantas paredes de alto
        private const float MaxOvershoot = 1.7f; // cuánto se muestra más allá de la pared: así no queda diminuta

        private static readonly Color Ink        = new Color32(0x12, 0x26, 0x3F, 0xFF);
        private static readonly Color Sky        = new Color32(0xE6, 0xF1, 0xF8, 0xFF);
        private static readonly Color Grid       = new Color32(0xCB, 0xDB, 0xE6, 0xFF);
        private static readonly Color Soil       = new Color32(0xE9, 0xDF, 0xCC, 0xFF);
        private static readonly Color Forecast   = new Color32(0x18, 0x49, 0xD6, 0xFF);
        private static readonly Color Shot       = new Color32(0xD9, 0x30, 0x1F, 0xFF);
        private static readonly Color Previous   = new Color32(0x7E, 0x90, 0xA3, 0xFF);
        private static readonly Color BatchHit   = new Color32(0xD9, 0x30, 0x1F, 0x90);
        private static readonly Color BatchMiss  = new Color32(0x7E, 0x90, 0xA3, 0x80);
        private static readonly Color Crate      = new Color32(0xE6, 0xB1, 0x6C, 0xFF);
        private static readonly Color CrateDark  = new Color32(0xD4, 0x99, 0x50, 0xFF);
        private static readonly Color CratePlank = new Color32(0x9A, 0x66, 0x2B, 0xFF);
        private static readonly Color HitCell    = new Color32(0xF0, 0x7A, 0x5C, 0xFF);
        private static readonly Color Spark      = new Color32(0xFF, 0xC8, 0x3A, 0xFF);
        private static readonly Color Metal      = new Color32(0x3E, 0x4C, 0x5E, 0xFF);

        private readonly VisualElement _plot   = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly VisualElement _labels = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly VisualElement _cursor = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly Label         _reading = new Label { pickingMode = PickingMode.Ignore };
        private readonly List<(Vector2[] curve, bool hit)> _batch = new List<(Vector2[], bool)>();

        private Vector2[] _curve;
        private Vector2[] _previous;
        private bool      _isForecast;
        private bool      _isBatch;
        private bool      _hit;
        private float     _angle;
        private Vector2   _muzzle;

        private float _wallDistance;
        private float _boxSize = 1f;
        private int   _rows;
        private int   _depth;

        // Escala vigente
        private float _marginLeft = MarginLeft;
        private float _xMax = 1f, _yMax = 1f, _scaleX = 1f, _scaleY = 1f, _stepX = 1f, _stepY = 1f;

        private Vector2? _pointed; // punto de la curva bajo el puntero, en metros

        public ShotProfile()
        {
            foreach (VisualElement layer in new[] { _plot, _labels, _cursor })
            {
                layer.StretchToParentSize();
                Add(layer);
            }
            _plot.generateVisualContent   += Draw;
            _cursor.generateVisualContent += DrawCursor;

            _reading.AddToClassList("chart-tag");
            _reading.AddToClassList("is-hover");
            _reading.style.display = DisplayStyle.None;
            Add(_reading);

            RegisterCallback<GeometryChangedEvent>(_ => Rescale());
            RegisterCallback<PointerMoveEvent>(e => Point(e.localPosition.x));
            RegisterCallback<PointerLeaveEvent>(_ => Point(null));
        }

        public void SetWall(float distance, float boxSize, int rows, int depth)
        {
            _wallDistance = distance;
            _boxSize      = boxSize;
            _rows         = rows;
            _depth        = depth;
        }

        public void ShowForecast(Vector2[] curve, Vector2[] previous, float angle, bool hit) => Show(curve, previous, angle, hit, isForecast: true);

        public void ShowShot(Vector2[] curve, Vector2[] previous, float angle, bool hit) => Show(curve, previous, angle, hit);

        /// <summary>Muestra un tiro de un lote. Quedan todos dibujados de fondo.</summary>
        public void ShowBatchShot(Vector2[] curve, float angle, bool hit)
        {
            _batch.Add((curve, hit));
            Show(curve, null, angle, hit, isBatch: true);
        }

        public void ClearBatch() => _batch.Clear();

        private void Show(Vector2[] curve, Vector2[] previous, float angle, bool hit, bool isForecast = false, bool isBatch = false)
        {
            _isBatch    = isBatch;
            _curve      = curve;
            _previous   = previous;
            _angle      = angle;
            _isForecast = isForecast;
            _hit        = hit;
            _muzzle     = curve[0];
            Rescale();
        }

        // ── Escala ────────────────────────────────────────────────────────────────

        private float WallNear   => _wallDistance - _boxSize * 0.5f;
        private float WallFar    => WallNear + _depth * _boxSize;
        private float WallHeight => _rows * _boxSize;

        private void Rescale(bool isRetry = false)
        {
            float width  = contentRect.width  - _marginLeft - MarginRight;
            float height = contentRect.height - MarginTop  - MarginBottom;
            if (_curve == null || float.IsNaN(width) || width <= 0f || height <= 0f) return;

            // Manda la curva nueva: las del lote y la anterior se recortan si no entran.
            float end = _curve[_curve.Length - 1].x;
            _xMax = Mathf.Max(5f, WallFar * 1.15f, Mathf.Min(end * 1.06f, WallFar * MaxOvershoot));

            _yMax = WallHeight * 1.15f;
            foreach (Vector2 p in _curve) if (p.x <= _xMax) _yMax = Mathf.Max(_yMax, p.y);
            if (_isBatch) _yMax = Mathf.Max(WallHeight, _muzzle.y) * MaxBatchRise; // fija, para que no salte entre tiros

            _scaleX = width / _xMax;
            _scaleY = Mathf.Min(_scaleX, height / _yMax);
            _yMax   = height / _scaleY;
            _stepX  = NiceStep(95f / _scaleX);
            _stepY  = NiceStep(40f / _scaleY);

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
            Point(null);
            _plot.MarkDirtyRepaint();
        }

        /// <summary>El menor 1, 2 o 5 × 10ⁿ que no baja de <paramref name="minimum"/>.</summary>
        private static float NiceStep(float minimum)
        {
            float power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(minimum)));
            foreach (float factor in new[] { 1f, 2f, 5f })
                if (power * factor >= minimum) return power * factor;
            return power * 10f;
        }

        private float GroundY => contentRect.height - MarginBottom;

        private Vector2 ToPixels(Vector2 meters) => new Vector2(_marginLeft + meters.x * _scaleX, GroundY - meters.y * _scaleY);

        // ── Textos ────────────────────────────────────────────────────────────────

        private void PlaceLabels()
        {
            _labels.Clear();
            for (int i = 0; i * _stepX <= _xMax; i++)
                AddLabel("axis-x", ToPixels(new Vector2(i * _stepX, 0f)), Numbers.Of(i * _stepX, "0.##") + (i > 0 ? " m" : ""));
            for (int i = 1; i * _stepY <= _yMax; i++)
                AddLabel("axis-y", ToPixels(new Vector2(0f, i * _stepY)), Numbers.Of(i * _stepY, "0.##"));

            if (HasApex(out Vector2 apex))
                AddLabel("chart-tag", ToPixels(apex) + new Vector2(0f, -10f), Numbers.Of(apex.y) + " m");

            Vector2 end = _curve[_curve.Length - 1];
            if (end.x > _xMax) // sigue fuera del gráfico
                AddLabel("chart-tag", new Vector2(contentRect.width - 118f, GroundY - 8f), $"cae a {Numbers.Of(end.x, "0")} m »");
            else if (!_hit)
                AddLabel("chart-tag", ToPixels(new Vector2(end.x, 0f)) + new Vector2(0f, -16f), Numbers.Of(end.x) + " m");
        }

        /// <summary>El punto más alto, si la curva sube y después baja dentro del gráfico.</summary>
        private bool HasApex(out Vector2 apex)
        {
            apex = _curve[0];
            foreach (Vector2 p in _curve) if (p.y > apex.y) apex = p;
            return apex != _curve[0] && apex != _curve[_curve.Length - 1] && apex.x <= _xMax &&
                   (apex.y - _curve[0].y) * _scaleY > 22f;
        }

        private void AddLabel(string className, Vector2 position, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            label.style.left = position.x;
            label.style.top  = position.y;
            _labels.Add(label);
        }

        // ── Puntero ───────────────────────────────────────────────────────────────

        private void Point(float? pixelX)
        {
            _pointed = null;
            float x = pixelX.HasValue ? (pixelX.Value - _marginLeft) / _scaleX : -1f;
            for (int i = 1; _curve != null && i < _curve.Length && !_pointed.HasValue && x <= _xMax; i++)
                if (x >= _curve[i - 1].x && x <= _curve[i].x)
                    _pointed = Vector2.Lerp(_curve[i - 1], _curve[i], Mathf.InverseLerp(_curve[i - 1].x, _curve[i].x, x));

            _reading.style.display = _pointed.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (_pointed.HasValue)
            {
                Vector2 pixel = ToPixels(_pointed.Value);
                bool    left  = pixel.x > contentRect.width - 270f;
                _reading.text       = $"a {Numbers.Of(_pointed.Value.x)} m, altura {Numbers.Of(_pointed.Value.y)} m";
                _reading.style.left = pixel.x + (left ? -262f : 14f);
                _reading.style.top  = Mathf.Clamp(pixel.y - 34f, 2f, GroundY - 34f);
            }
            _cursor.MarkDirtyRepaint();
        }

        private void DrawCursor(MeshGenerationContext context)
        {
            if (!_pointed.HasValue) return;
            Painter2D p     = context.painter2D;
            Vector2   pixel = ToPixels(_pointed.Value);
            p.strokeColor = Ink;
            PixelLine(p, 1.5f, pixel, new Vector2(pixel.x, GroundY));
            Disc(p, pixel, 8f, Color.white);
            Disc(p, pixel, 5.5f, Ink);
        }

        // ── Dibujo ────────────────────────────────────────────────────────────────

        private void Draw(MeshGenerationContext context)
        {
            if (_curve == null) return;
            Painter2D p     = context.painter2D;
            Color     color = _isForecast ? Forecast : Shot;

            DrawBackground(p);
            DrawArea(p, color);
            foreach (var (curve, hit) in _batch) DrawCurve(p, curve, 2.5f, hit ? BatchHit : BatchMiss);
            if (_previous != null) DrawDashed(p, _previous);
            DrawWall(p);
            DrawCurve(p, _curve, 9f, Color.white);
            DrawCurve(p, _curve, 5f, color);
            if (HasApex(out Vector2 apex))
            {
                Disc(p, ToPixels(apex), 7f, Color.white);
                Disc(p, ToPixels(apex), 4.5f, color);
            }
            DrawEnd(p, color);
            DrawCannon(p);
        }

        private void DrawBackground(Painter2D p)
        {
            float width = contentRect.width;
            PixelRect(p, new Rect(0f, 0f, width, GroundY), Sky);
            PixelRect(p, new Rect(0f, GroundY, width, contentRect.height - GroundY), Soil);

            p.strokeColor = Grid;
            for (int i = 1; i * _stepY <= _yMax; i++)
            {
                float y = ToPixels(new Vector2(0f, i * _stepY)).y;
                PixelLine(p, 1.5f, new Vector2(_marginLeft, y), new Vector2(width, y));
            }
            for (int i = 0; i * _stepX <= _xMax; i++)
            {
                float x = ToPixels(new Vector2(i * _stepX, 0f)).x;
                PixelLine(p, 1.5f, new Vector2(x, 0f), new Vector2(x, GroundY));
            }

            p.strokeColor = Ink;
            PixelLine(p, 3f, new Vector2(0f, GroundY), new Vector2(width, GroundY));
        }

        /// <summary>Relleno suave entre la curva y el suelo.</summary>
        private void DrawArea(Painter2D p, Color color)
        {
            color.a     = 0.1f;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(ToPixels(_curve[0]).x, GroundY));
            Vector2 last = ToPixels(_curve[0]);
            foreach (Vector2 point in _curve)
            {
                if (point.x > _xMax * 1.05f) break;
                last = ToPixels(point);
                p.LineTo(last);
            }
            p.LineTo(new Vector2(last.x, GroundY));
            p.ClosePath();
            p.Fill();
        }

        private void DrawWall(Painter2D p)
        {
            if (_rows == 0 || _depth == 0) return;

            float cell    = _boxSize * Mathf.Min(_scaleX, _scaleY);
            bool  fine    = cell >= MinCell;
            bool  crossed = cell >= CrossedCell;
            int   hitRow  = Mathf.Clamp(Mathf.FloorToInt(_curve[_curve.Length - 1].y / _boxSize), 0, _rows - 1);

            if (!fine) MeterRect(p, new Vector2(WallNear, 0f), new Vector2(WallFar, WallHeight), Crate);
            for (int r = 0; fine && r < _rows; r++)
            for (int d = 0; d < _depth; d++)
            {
                var min = new Vector2(WallNear + d * _boxSize, r * _boxSize);
                var max = min + Vector2.one * _boxSize;
                MeterRect(p, min, max, _hit && d == 0 && r == hitRow ? HitCell : (r + d) % 2 == 0 ? Crate : CrateDark);

                p.strokeColor = CratePlank;
                if (crossed)
                {
                    Vector2 inset = Vector2.one * _boxSize * 0.16f;
                    Line(p, cell * 0.09f, min + inset, max - inset);
                    Line(p, cell * 0.09f, new Vector2(min.x + inset.x, max.y - inset.y), new Vector2(max.x - inset.x, min.y + inset.y));
                }
                p.strokeColor = Ink;
                Outline(p, crossed ? 2f : 1.2f, min, max);
            }

            p.strokeColor = Ink;
            Outline(p, 3f, new Vector2(WallNear, 0f), new Vector2(WallFar, WallHeight));
        }

        /// <summary>Dónde termina el tiro: un estallido contra las cajas o una marca en el suelo.</summary>
        private void DrawEnd(Painter2D p, Color color)
        {
            Vector2 end = _curve[_curve.Length - 1];
            if (end.x > _xMax) return;
            Vector2 center = ToPixels(end);

            if (_hit)
            {
                Star(p, center, 21f, 10f, Ink);
                Star(p, center, 16f, 7.5f, _isForecast ? Color.white : Spark);
            }
            else Disc(p, center, 11f, Color.white);
            Disc(p, center, _hit ? 5f : 7.5f, color);
        }

        private void DrawCannon(Painter2D p)
        {
            Vector2 muzzle    = ToPixels(_muzzle);
            float   radians   = _angle * Mathf.Deg2Rad;
            var     direction = new Vector2(Mathf.Cos(radians) * _scaleX, -Mathf.Sin(radians) * _scaleY).normalized;
            var     side      = new Vector2(-direction.y, direction.x);
            Vector2 breech    = muzzle - direction * BarrelPixels;
            breech.y = Mathf.Min(breech.y, GroundY - LegPixels);

            // Trípode
            Vector2 mount = Vector2.Lerp(breech, muzzle, 0.3f);
            p.strokeColor = Ink;
            PixelLine(p, 5f, mount, new Vector2(mount.x - LegPixels, GroundY));
            PixelLine(p, 5f, mount, new Vector2(mount.x + LegPixels, GroundY));
            PixelLine(p, 5f, mount, new Vector2(mount.x, GroundY));

            // Tubo más ancho atrás, con el anillo de la boca.
            p.fillColor   = Metal;
            p.strokeColor = Ink;
            p.lineWidth   = 2.5f;
            p.lineJoin    = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(breech + side * 9f);
            p.LineTo(muzzle + side * 6f);
            p.LineTo(muzzle - side * 6f);
            p.LineTo(breech - side * 9f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
            PixelLine(p, 6f, muzzle + side * 8f, muzzle - side * 8f);
        }

        private void DrawCurve(Painter2D p, Vector2[] curve, float thickness, Color color)
        {
            p.strokeColor = color;
            p.lineWidth   = thickness;
            p.lineJoin    = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(ToPixels(curve[0]));
            for (int i = 1; i < curve.Length; i++)
            {
                p.LineTo(ToPixels(curve[i]));
                if (curve[i].x > _xMax * 1.05f) break; // el resto queda fuera del gráfico
            }
            p.Stroke();
        }

        private void DrawDashed(Painter2D p, Vector2[] curve)
        {
            const float dash = 10f, gap = 9f;
            p.strokeColor = Previous;
            p.lineWidth   = 3.5f;
            p.BeginPath();

            float   travelled = 0f;
            Vector2 from      = ToPixels(curve[0]);
            for (int i = 1; i < curve.Length && curve[i].x <= _xMax * 1.05f; i++)
            {
                Vector2 to     = ToPixels(curve[i]);
                bool    inside = to.y > -20f;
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

        // ── Trazos ────────────────────────────────────────────────────────────────

        private void MeterRect(Painter2D p, Vector2 min, Vector2 max, Color color)
        {
            Vector2 topLeft = ToPixels(new Vector2(min.x, max.y));
            PixelRect(p, new Rect(topLeft, ToPixels(new Vector2(max.x, min.y)) - topLeft), color);
        }

        private void Outline(Painter2D p, float thickness, Vector2 min, Vector2 max)
        {
            p.lineWidth = thickness;
            Trace(p, ToPixels(new Vector2(min.x, max.y)), ToPixels(new Vector2(max.x, min.y)));
            p.Stroke();
        }

        private void Line(Painter2D p, float thickness, Vector2 from, Vector2 to) =>
            PixelLine(p, thickness, ToPixels(from), ToPixels(to));

        private static void PixelRect(Painter2D p, Rect rect, Color color)
        {
            p.fillColor = color;
            Trace(p, rect.min, rect.max);
            p.Fill();
        }

        private static void Trace(Painter2D p, Vector2 min, Vector2 max)
        {
            p.BeginPath();
            p.MoveTo(min);
            p.LineTo(new Vector2(max.x, min.y));
            p.LineTo(max);
            p.LineTo(new Vector2(min.x, max.y));
            p.ClosePath();
        }

        private static void PixelLine(Painter2D p, float thickness, Vector2 from, Vector2 to)
        {
            p.lineWidth = thickness;
            p.BeginPath();
            p.MoveTo(from);
            p.LineTo(to);
            p.Stroke();
        }

        private static void Disc(Painter2D p, Vector2 center, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.Fill();
        }

        private static void Star(Painter2D p, Vector2 center, float outer, float inner, Color color)
        {
            const int Points = 9;
            p.fillColor = color;
            p.BeginPath();
            for (int i = 0; i < Points * 2; i++)
            {
                float angle = Mathf.PI * i / Points;
                Vector2 corner = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? outer : inner);
                if (i == 0) p.MoveTo(corner);
                else        p.LineTo(corner);
            }
            p.ClosePath();
            p.Fill();
        }
    }
}
