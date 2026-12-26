using System;
using BallisticSimulator.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Resultado de un lote de un vistazo. Si varían el ángulo y la velocidad, es un mapa de color: ángulo
    /// a lo ancho y velocidad a lo alto. Si varía uno solo, son barras. Se completa a medida que se dispara.
    /// </summary>
    [UxmlElement]
    public partial class BatchMap : VisualElement
    {
        private const float MarginLeft   = 44f;
        private const float MarginBottom = 26f;
        private const float Gap          = 2f;
        private const float LabelPixels  = 46f; // lugar que necesita cada número del eje

        private static readonly Color Ink     = new Color32(0x12, 0x26, 0x3F, 0xFF);
        private static readonly Color Empty   = new Color32(0xD3, 0xDC, 0xE5, 0xFF);
        private static readonly Color Miss    = new Color32(0xF9, 0xFB, 0xFC, 0xFF);
        private static readonly Color HitLow  = new Color32(0xF8, 0xD9, 0xA0, 0xFF);
        private static readonly Color HitHigh = new Color32(0xD9, 0x30, 0x1F, 0xFF);
        private static readonly Color Chosen  = new Color32(0x18, 0x49, 0xD6, 0xFF);

        private ShotData[] _shots = Array.Empty<ShotData>(); // por columna y, dentro de ella, por fila
        private int        _columns, _rows;
        private bool       _isBars;
        private int        _filled;
        private int        _hover = -1;
        private int        _most;

        /// <summary>El puntero pasa por un tiro, o por ninguno (null).</summary>
        public event Action<ShotData> Hovered;

        /// <summary>Se eligió un tiro.</summary>
        public event Action<ShotData> Picked;

        /// <summary>El tiro que movió más cajas; si hay empate, el que golpeó más. Null si ninguno acertó.</summary>
        public ShotData Best { get; private set; }

        public int Hits { get; private set; }

        public int Filled => _filled;

        public BatchMap()
        {
            generateVisualContent += Draw;
            RegisterCallback<PointerMoveEvent>(e => Hover(IndexAt(e.localPosition)));
            RegisterCallback<PointerLeaveEvent>(_ => Hover(-1));
            RegisterCallback<ClickEvent>(_ => { if (_hover >= 0) Picked?.Invoke(_shots[_hover]); });
        }

        /// <summary>Prepara el mapa vacío. El lote recorre todas las velocidades de cada ángulo antes de pasar al siguiente.</summary>
        public void Begin(int angles, float angleMin, float angleStep, int velocities, float velocityMin, float velocityStep)
        {
            _shots  = new ShotData[angles * velocities];
            _filled = _most = Hits = 0;
            _hover  = -1;
            Best    = null;

            _isBars = angles == 1 || velocities == 1;
            bool alongVelocity = angles == 1;
            _columns = alongVelocity ? velocities : angles;
            _rows    = _isBars ? 1 : velocities;

            Clear();
            LabelAxis("is-x", _columns, alongVelocity ? velocityMin : angleMin, alongVelocity ? velocityStep : angleStep, alongVelocity ? "" : "°");
            if (!_isBars) LabelAxis("is-y", _rows, velocityMin, velocityStep, "");
            MarkDirtyRepaint();
        }

        public void Add(ShotData shot)
        {
            if (_filled >= _shots.Length) return;
            _shots[_filled++] = shot;
            if (shot.ImpactHit)
            {
                Hits++;
                _most = Mathf.Max(_most, Score(shot));
                if (Best == null || Score(shot) > Score(Best)) Best = shot;
            }
            MarkDirtyRepaint();
        }

        // Mover una caja vale más que cualquier cantidad de cajas solo rozadas.
        private static int Score(ShotData shot) => shot.BoxesDown * 1000 + shot.BoxesHit;

        private void LabelAxis(string className, int count, float min, float step, string unit)
        {
            bool  isX    = className == "is-x";
            float length = isX ? 336f : 124f; // solo decide cuántos números entran
            int   every  = Mathf.Max(1, Mathf.CeilToInt(count * (isX ? LabelPixels : 24f) / length));
            for (int i = 0; i < count; i += every)
            {
                var label = new Label(Numbers.Of(min + i * step, "0.#") + unit) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("batch-axis");
                label.AddToClassList(className);
                Add(label);
                int cell = i;
                label.RegisterCallback<GeometryChangedEvent>(_ => PlaceLabel(label, cell, isX));
            }
        }

        private void PlaceLabel(Label label, int cell, bool isX)
        {
            Rect rect = CellRect(isX ? cell : 0, isX ? 0 : cell);
            label.style.left = isX ? rect.center.x : MarginLeft - 6f;
            label.style.top  = isX ? contentRect.height - MarginBottom + 3f : rect.center.y;
        }

        private Rect CellRect(int column, int row)
        {
            float width  = (contentRect.width - MarginLeft) / Mathf.Max(1, _columns);
            float height = (contentRect.height - MarginBottom) / Mathf.Max(1, _rows);
            return new Rect(MarginLeft + column * width, contentRect.height - MarginBottom - (row + 1) * height,
                width - Gap, height - Gap);
        }

        private int IndexAt(Vector2 position)
        {
            if (_shots.Length == 0) return -1;
            int column = Mathf.FloorToInt((position.x - MarginLeft) / (contentRect.width - MarginLeft) * _columns);
            int row    = Mathf.FloorToInt((contentRect.height - MarginBottom - position.y) / (contentRect.height - MarginBottom) * _rows);
            if (column < 0 || column >= _columns || row < 0 || row >= _rows) return -1;
            int index = column * _rows + row;
            return index < _filled ? index : -1;
        }

        private void Hover(int index)
        {
            if (index == _hover) return;
            _hover = index;
            MarkDirtyRepaint();
            Hovered?.Invoke(index < 0 ? null : _shots[index]);
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            for (int i = 0; i < _shots.Length; i++)
            {
                Rect     cell = CellRect(i / _rows, i % _rows);
                ShotData shot = i < _filled ? _shots[i] : null;
                float    amount = shot != null && shot.ImpactHit
                    ? Mathf.Lerp(0.12f, 1f, Mathf.Sqrt(Score(shot) / (float)Mathf.Max(1, _most))) : 0f;

                Fill(p, cell, shot == null ? Empty : Miss);
                if (amount > 0f)
                {
                    Color color = Color.Lerp(HitLow, HitHigh, amount);
                    Fill(p, _isBars ? new Rect(cell.x, cell.yMax - cell.height * amount, cell.width, cell.height * amount) : cell, color);
                }

                bool isBest = shot != null && shot == Best;
                if (i == _hover || isBest) Outline(p, cell, i == _hover ? Chosen : Ink);
            }
        }

        private static void Trace(Painter2D p, Rect rect)
        {
            p.BeginPath();
            p.MoveTo(rect.min);
            p.LineTo(new Vector2(rect.xMax, rect.yMin));
            p.LineTo(rect.max);
            p.LineTo(new Vector2(rect.xMin, rect.yMax));
            p.ClosePath();
        }

        private static void Fill(Painter2D p, Rect rect, Color color)
        {
            p.fillColor = color;
            Trace(p, rect);
            p.Fill();
        }

        private static void Outline(Painter2D p, Rect rect, Color color)
        {
            p.strokeColor = color;
            p.lineWidth   = 3f;
            Trace(p, rect);
            p.Stroke();
        }
    }
}
