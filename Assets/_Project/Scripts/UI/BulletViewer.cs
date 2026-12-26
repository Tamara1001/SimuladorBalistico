using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Muestra el proyectil a escala junto a un objeto conocido, para darse una idea de su tamaño.
    /// Los cambios de tamaño se animan.
    /// </summary>
    [UxmlElement]
    public partial class BulletViewer : VisualElement
    {
        private enum Look { Coin, Tennis, Football }

        private const float Fill       = 0.94f; // parte del alto que ocupa el más grande de los dos
        private const float Smoothing  = 14f;
        private const float MinPixels  = 2.5f;
        private const long  FrameMs    = 16;
        private const float SmallRatio = 0.45f; // si la bala es más chica que esto, sirve una referencia menor

        private static readonly (Look look, string name, float diameter)[] References =
        {
            (Look.Coin,     "una moneda",             23f),
            (Look.Tennis,   "una pelota de tenis",    67f),
            (Look.Football, "una pelota de fútbol",  220f),
        };

        private static readonly Color Ink       = new Color32(0x12, 0x26, 0x3F, 0xFF);
        private static readonly Color Iron      = new Color32(0x4A, 0x55, 0x63, 0xFF);
        private static readonly Color IronShade = new Color32(0x33, 0x3C, 0x48, 0xFF);
        private static readonly Color IronShine = new Color32(0xA9, 0xB6, 0xC4, 0xFF);
        private static readonly Color Gold      = new Color32(0xE8, 0xB9, 0x4A, 0xFF);
        private static readonly Color Lime      = new Color32(0xD5, 0xE3, 0x4F, 0xFF);

        private int   _reference;
        private float _bullet, _bulletTarget;       // diámetros en milímetros
        private float _known,  _knownTarget;
        private readonly IVisualElementScheduledItem _animation;

        public BulletViewer()
        {
            generateVisualContent += Draw;
            _animation = schedule.Execute(Animate).Every(FrameMs);
            _animation.Pause();
        }

        /// <summary>Cambia el tamaño y devuelve el nombre del objeto con el que se compara.</summary>
        public string Show(float radiusMm)
        {
            _bulletTarget = radiusMm * 2f;
            _reference    = References.Length - 1;
            for (int i = 0; i < References.Length; i++)
            {
                if (_bulletTarget * SmallRatio > References[i].diameter) continue;
                _reference = i;
                break;
            }
            _knownTarget = References[_reference].diameter;
            if (_bullet <= 0f) { _bullet = _bulletTarget; _known = _knownTarget; }
            _animation.Resume();
            return References[_reference].name;
        }

        private void Animate(TimerState time)
        {
            float blend = 1f - Mathf.Exp(-Smoothing * time.deltaTime / 1000f);
            _bullet = Mathf.Lerp(_bullet, _bulletTarget, blend);
            _known  = Mathf.Lerp(_known, _knownTarget, blend);
            if (Mathf.Abs(_bullet - _bulletTarget) < 0.05f && Mathf.Abs(_known - _knownTarget) < 0.05f)
            {
                _bullet = _bulletTarget;
                _known  = _knownTarget;
                _animation.Pause();
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_bullet <= 0f) return;
            Painter2D p     = context.painter2D;
            float     width = contentRect.width, ground = contentRect.height - 3f;

            // Entran los dos: por alto, y uno al lado del otro.
            float scale  = Mathf.Min(ground * Fill / Mathf.Max(_bullet, _known), (width - 24f) / (_bullet + _known));
            float bullet = Mathf.Max(MinPixels, _bullet * scale * 0.5f);
            float known  = _known * scale * 0.5f;
            float left   = (width - (bullet + known) * 2f - 18f) * 0.5f;

            p.strokeColor = Ink;
            p.lineWidth   = 3f;
            p.BeginPath();
            p.MoveTo(new Vector2(0f, ground));
            p.LineTo(new Vector2(width, ground));
            p.Stroke();

            DrawBullet(p, new Vector2(left + bullet, ground - bullet), bullet);
            DrawReference(p, new Vector2(left + bullet * 2f + 18f + known, ground - known), known);
        }

        private static void DrawBullet(Painter2D p, Vector2 center, float radius)
        {
            Disc(p, center, radius, IronShade);
            Disc(p, center + new Vector2(-0.08f, -0.1f) * radius, radius * 0.86f, Iron);
            Disc(p, center + new Vector2(-0.34f, -0.38f) * radius, radius * 0.2f, IronShine);
            Ring(p, center, radius);
        }

        private void DrawReference(Painter2D p, Vector2 center, float radius)
        {
            p.lineWidth = Mathf.Max(1.5f, radius * 0.05f);
            switch (References[_reference].look)
            {
                case Look.Coin:
                    Disc(p, center, radius, Gold);
                    Ring(p, center, radius);
                    Ring(p, center, radius * 0.74f);
                    break;
                case Look.Tennis:
                    Disc(p, center, radius, Lime);
                    Ring(p, center, radius);
                    p.strokeColor = Color.white;
                    p.lineWidth   = radius * 0.1f;
                    // Dos costuras: arcos de círculos centrados a los costados.
                    p.BeginPath(); p.Arc(center + Vector2.left  * radius * 1.35f, radius, -42f, 42f);  p.Stroke();
                    p.BeginPath(); p.Arc(center + Vector2.right * radius * 1.35f, radius, 138f, 222f); p.Stroke();
                    break;
                default:
                    Disc(p, center, radius, Color.white);
                    p.fillColor   = Ink;
                    p.strokeColor = Ink;
                    Pentagon(p, center, radius * 0.34f, -90f);
                    for (int i = 0; i < 5; i++)
                    {
                        Vector2 direction = Polar(-90f + i * 72f);
                        p.BeginPath();
                        p.MoveTo(center + direction * radius * 0.34f);
                        p.LineTo(center + direction * radius * 0.72f);
                        p.Stroke();
                        Pentagon(p, center + direction * radius * 0.8f, radius * 0.16f, 90f + i * 72f);
                    }
                    Ring(p, center, radius);
                    break;
            }
        }

        private static Vector2 Polar(float degrees) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        private static void Pentagon(Painter2D p, Vector2 center, float radius, float start)
        {
            p.BeginPath();
            p.MoveTo(center + Polar(start) * radius);
            for (int i = 1; i < 5; i++) p.LineTo(center + Polar(start + i * 72f) * radius);
            p.ClosePath();
            p.Fill();
        }

        private static void Disc(Painter2D p, Vector2 center, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.Fill();
        }

        private static void Ring(Painter2D p, Vector2 center, float radius)
        {
            p.strokeColor = Ink;
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.ClosePath();
            p.Stroke();
        }
    }
}
