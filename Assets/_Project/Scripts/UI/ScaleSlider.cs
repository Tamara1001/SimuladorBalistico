using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Deslizador de la tabla de tiro. Con <see cref="marks"/> se dibuja como una regla graduada; sin
    /// ellas, como una línea simple. En escala logarítmica los valores chicos tienen tanto lugar como los grandes.
    /// </summary>
    [UxmlElement]
    public partial class ScaleSlider : VisualElement
    {
        private const float RulerY = 23f;

        private static readonly Color Ink   = new Color32(0x12, 0x26, 0x3F, 0xFF);
        private static readonly Color Thumb = new Color32(0x18, 0x49, 0xD6, 0xFF);

        private static readonly Color Track = new Color32(0x7E, 0x90, 0xA3, 0xFF);

        [UxmlAttribute] public bool logarithmic { get; set; }

        /// <summary>Valores con número debajo, separados por coma.</summary>
        [UxmlAttribute] public string marks { get; set; } = "";

        /// <summary>Distancia entre marcas sin número. En escala logarítmica se ignora.</summary>
        [UxmlAttribute] public float minorStep { get; set; }

        /// <summary>Redondeo al arrastrar. Con 0 se redondea a tres cifras significativas.</summary>
        [UxmlAttribute] public float dragStep { get; set; }

        /// <summary>El usuario movió el deslizador.</summary>
        public event Action<float> Dragged;

        private float   _min;
        private float   _max = 1f;
        private float   _value;
        private float[] _marks = Array.Empty<float>();

        public ScaleSlider()
        {
            AddToClassList("scale-slider");
            generateVisualContent += Draw;
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(e => { if (this.HasPointerCapture(e.pointerId)) Drag(e.localPosition.x); });
            RegisterCallback<PointerUpEvent>(e => this.ReleasePointer(e.pointerId));
        }

        public float Value
        {
            get => _value;
            set { _value = Mathf.Clamp(value, _min, _max); MarkDirtyRepaint(); }
        }

        public void SetRange(float min, float max)
        {
            _min = min;
            _max = max;
            BuildMarks();
            Value = _value;
        }

        private void BuildMarks()
        {
            Clear();
            string[] parts = marks.Split(',', StringSplitOptions.RemoveEmptyEntries);
            _marks = Array.ConvertAll(parts, p => float.Parse(p, CultureInfo.InvariantCulture));

            foreach (float mark in _marks)
            {
                var label = new Label(Numbers.Of(mark, "0")) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("scale-mark");
                label.style.left = Length.Percent(ToFraction(mark) * 100f);
                Add(label);
            }
        }

        private void OnPointerDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            this.CapturePointer(e.pointerId);
            Drag(e.localPosition.x);
            e.StopPropagation();
        }

        private void Drag(float x)
        {
            float t     = Mathf.Clamp01(x / contentRect.width);
            float value = logarithmic ? _min * Mathf.Pow(_max / _min, t) : Mathf.Lerp(_min, _max, t);
            Dragged?.Invoke(Snap(value));
        }

        private float Snap(float value)
        {
            float step = dragStep > 0f
                ? dragStep
                : Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(Mathf.Max(value, 0.001f))) - 2f);
            return Mathf.Clamp(Mathf.Round(value / step) * step, _min, _max);
        }

        private float ToFraction(float value) => logarithmic
            ? Mathf.Log(value / _min) / Mathf.Log(_max / _min)
            : Mathf.InverseLerp(_min, _max, value);

        // ── Dibujo ────────────────────────────────────────────────────────────────

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p     = context.painter2D;
            float     width = contentRect.width;
            float     x     = ToFraction(_value) * width;
            bool      ruler = _marks.Length > 0;
            float     y     = ruler ? RulerY : contentRect.height * 0.5f;

            p.strokeColor = ruler ? Ink : Track;
            Line(p, 3f, 0f, y, width, y);
            if (ruler)
            {
                DrawMinorMarks(p, width);
                foreach (float mark in _marks) Tick(p, mark, width, 13f, 3f);
            }

            // El tramo recorrido, en azul: se lee cuánto falta sin mirar el número.
            p.strokeColor = Thumb;
            Line(p, 5f, 0f, y, x, y);

            p.fillColor = Thumb;
            p.BeginPath();
            if (ruler)
            {
                p.MoveTo(new Vector2(x, y + 1f));
                p.LineTo(new Vector2(x - 11f, y - 11f));
                p.LineTo(new Vector2(x - 11f, y - 23f));
                p.LineTo(new Vector2(x + 11f, y - 23f));
                p.LineTo(new Vector2(x + 11f, y - 11f));
                p.ClosePath();
            }
            else p.Arc(new Vector2(x, y), 9f, 0f, 360f);
            p.Fill();
        }

        private void DrawMinorMarks(Painter2D p, float width)
        {
            if (logarithmic)
            {
                for (float decade = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(_min))); decade < _max; decade *= 10f)
                    for (int i = 1; i < 10; i++)
                        if (decade * i >= _min && decade * i <= _max) Tick(p, decade * i, width, 7f, 2f);
            }
            else if (minorStep > 0f)
            {
                for (float v = _min; v <= _max; v += minorStep) Tick(p, v, width, 7f, 2f);
            }
        }

        private void Tick(Painter2D p, float value, float width, float height, float thickness)
        {
            float x = ToFraction(value) * width;
            Line(p, thickness, x, RulerY - height, x, RulerY);
        }

        private static void Line(Painter2D p, float thickness, float x0, float y0, float x1, float y1)
        {
            p.lineWidth = thickness;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, y0));
            p.LineTo(new Vector2(x1, y1));
            p.Stroke();
        }
    }
}
