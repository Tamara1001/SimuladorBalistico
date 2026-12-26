using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>Íconos de la barra, dibujados con líneas: "music", "sound" y "chevron" (apunta hacia abajo).</summary>
    [UxmlElement]
    public partial class UiIcon : VisualElement
    {
        private static readonly Color Ink   = new Color32(0x12, 0x26, 0x3F, 0xFF);
        private static readonly Color Muted = new Color32(0x7E, 0x90, 0xA3, 0xFF);
        private static readonly Color Red   = new Color32(0xD9, 0x30, 0x1F, 0xFF);

        [UxmlAttribute] public string kind { get; set; } = "chevron";

        private bool _crossed;

        /// <summary>Tachado: lo que el ícono representa está apagado.</summary>
        public bool Crossed
        {
            get => _crossed;
            set { _crossed = value; MarkDirtyRepaint(); }
        }

        public UiIcon() => generateVisualContent += Draw;

        // Las medidas están pensadas sobre una grilla de 24 × 24.
        private void Draw(MeshGenerationContext context)
        {
            Painter2D p     = context.painter2D;
            float     scale = contentRect.width / 24f;
            Vector2 At(float x, float y) => new Vector2(x, y) * scale;

            p.strokeColor = p.fillColor = _crossed ? Muted : Ink;
            p.lineWidth   = 2.4f * scale;
            p.lineCap     = LineCap.Round;
            p.lineJoin    = LineJoin.Round;

            switch (kind)
            {
                case "music":
                    Line(p, At(9f, 18f), At(9f, 5f), At(19f, 3f), At(19f, 16f));
                    Dot(p, At(6.4f, 18f), 3f * scale);
                    Dot(p, At(16.4f, 16f), 3f * scale);
                    break;
                case "sound":
                    p.BeginPath();
                    p.MoveTo(At(3f, 9f)); p.LineTo(At(7f, 9f)); p.LineTo(At(12f, 4.5f));
                    p.LineTo(At(12f, 19.5f)); p.LineTo(At(7f, 15f)); p.LineTo(At(3f, 15f));
                    p.ClosePath();
                    p.Fill();
                    p.BeginPath(); p.Arc(At(12.5f, 12f), 4.4f * scale, -50f, 50f); p.Stroke();
                    p.BeginPath(); p.Arc(At(12.5f, 12f), 8.6f * scale, -50f, 50f); p.Stroke();
                    break;
                default:
                    Line(p, At(5f, 9f), At(12f, 16f), At(19f, 9f));
                    break;
            }

            if (!_crossed) return;
            p.strokeColor = Red;
            Line(p, At(3f, 21f), At(21f, 3f));
        }

        private static void Line(Painter2D p, params Vector2[] points)
        {
            p.BeginPath();
            p.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) p.LineTo(points[i]);
            p.Stroke();
        }

        private static void Dot(Painter2D p, Vector2 center, float radius)
        {
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.Fill();
        }
    }
}
