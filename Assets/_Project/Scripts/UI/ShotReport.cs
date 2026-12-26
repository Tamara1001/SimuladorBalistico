using System.Collections.Generic;
using BallisticSimulator.Core;
using BallisticSimulator.Data;
using BallisticSimulator.Physics;
using BallisticSimulator.Targets;
using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Franja inferior: perfil del tiro con los valores previstos y, al terminar, el resultado
    /// comparado con el tiro anterior.
    /// </summary>
    public class ShotReport
    {
        private const int CurvePoints = 160;

        private readonly ShotProfile _profile;
        private readonly Label       _currentLegend;
        private readonly Label       _previousLegend;
        private readonly VisualElement _currentSwatch;
        private readonly Label       _title;
        private readonly Label       _detail;
        private readonly Label       _previousDetail;
        private readonly VisualElement _table;
        private readonly VisualElement _forecast;

        private Vector2[] _lastPath;
        private Vector2[] _beforeLastPath;
        private ShotData  _lastShot;

        public ShotReport(VisualElement hud)
        {
            _profile        = hud.Q<ShotProfile>("shot-profile");
            _currentLegend  = hud.Q<Label>("legend-current");
            _previousLegend = hud.Q<Label>("legend-previous");
            _currentSwatch  = hud.Q("legend-current-swatch");
            _title          = hud.Q<Label>("result-title");
            _detail         = hud.Q<Label>("result-detail");
            _previousDetail = hud.Q<Label>("result-previous");
            _table          = hud.Q("result-table");
            _forecast       = hud.Q("forecast");
        }

        // ── Antes de disparar ─────────────────────────────────────────────────────

        public void ShowForecast(BallisticParameters shot, float muzzleHeight, TargetGridConfig wall)
        {
            float angle = shot.AngleDegrees, v0 = shot.InitialVelocity, g = shot.Gravity;

            var origin = new Vector3(0f, muzzleHeight, 0f);
            Vector2[] curve = System.Array.ConvertAll(
                BulletPhysics.ComputeTrajectoryPoints(origin, angle, v0, g, 0f, CurvePoints), p => (Vector2)p);

            // ¿Pasa por la cara de la pared?
            float near   = wall.Distance - wall.BoxSize * 0.5f;
            float vx     = v0 * Mathf.Cos(angle * Mathf.Deg2Rad);
            float ground = BulletPhysics.FlightTimeToGround(angle, v0, g, muzzleHeight);
            float toWall = vx > 0.001f ? near / vx : float.PositiveInfinity;
            bool  hits   = toWall < ground &&
                           BulletPhysics.Position(origin, angle, v0, g, toWall).y <= wall.Rows * wall.BoxSize;
            float end    = hits ? toWall : ground;

            if (hits) curve = CutAt(curve, near);

            // Si choca con la pared antes del punto más alto, cuenta solo lo que llegó a subir.
            bool  reachesApex = BulletPhysics.TimeToApex(angle, v0, g) <= end;
            float rise        = reachesApex
                ? BulletPhysics.MaxHeight(angle, v0, g)
                : BulletPhysics.Position(origin, angle, v0, g, end).y - muzzleHeight;

            SetForecast("height", "Altura ganada", Numbers.Of(rise) + " m");
            SetForecast("time", hits ? "Tiempo al blanco" : "Tiempo de vuelo", Numbers.Of(end, "0.00") + " s");
            if (hits) SetForecast("end", "Velocidad final", Numbers.Of(BulletPhysics.Speed(angle, v0, g, end)) + " m/s");
            else      SetForecast("end", toWall < ground ? "Pasa y cae a" : "Cae corto, a", Numbers.Of(vx * end) + " m");

            _profile.SetWall(wall.Distance, wall.BoxSize, wall.Rows, wall.Depth);
            _profile.ShowForecast(curve, _lastPath, angle);
            SetLegend("Previsto", isForecast: true, _lastShot != null ? $"N.º {_lastShot.ShotId}" : null);
        }

        /// <summary>Recorta la curva donde llega a la distancia <paramref name="x"/>.</summary>
        private static Vector2[] CutAt(Vector2[] curve, float x)
        {
            int next = System.Array.FindIndex(curve, p => p.x >= x);
            if (next <= 0) return curve;

            var cut = new Vector2[next + 1];
            System.Array.Copy(curve, cut, next);
            float t = Mathf.InverseLerp(curve[next - 1].x, curve[next].x, x);
            cut[next] = Vector2.Lerp(curve[next - 1], curve[next], t);
            return cut;
        }

        private void SetForecast(string name, string caption, string value)
        {
            _forecast.Q<Label>($"forecast-{name}-caption").text = caption;
            _forecast.Q<Label>($"forecast-{name}").text         = value;
        }

        // ── Después de disparar ───────────────────────────────────────────────────

        public void ShowShot(ShotData shot, IReadOnlyList<Vector3> path)
        {
            ShotData previous = _lastShot;
            _beforeLastPath = _lastPath;
            _lastPath       = Simplify(path);
            _lastShot       = shot;

            _profile.ShowShot(_lastPath, _beforeLastPath, shot.AngleDegrees, shot.ImpactHit);
            SetLegend($"N.º {shot.ShotId}", isForecast: false, previous != null ? $"N.º {previous.ShotId}" : null);

            _title.text          = shot.ImpactHit ? "Impacto" : "Sin impacto";
            _detail.text         = Describe(shot);
            _previousDetail.text = previous == null ? "" : $"El tiro anterior: {Describe(previous).ToLowerInvariant()}";
            FillTable(shot, previous);
        }

        private static string Describe(ShotData shot)
        {
            if (shot.ImpactHit)
                return $"{shot.BoxesHit} de {shot.BoxCount} cajas golpeadas, a {Numbers.Of(shot.RelativeVelocity)} m/s";
            if (shot.RangeM < shot.BoxDistanceM)
                return $"Cayó corto, a {Numbers.Of(shot.RangeM)} m";
            return $"Pasó la pared y cayó a {Numbers.Of(shot.RangeM)} m";
        }

        private void FillTable(ShotData shot, ShotData previous)
        {
            _table.Clear();
            AddRow("", previous == null ? "" : $"N.º {previous.ShotId}", $"N.º {shot.ShotId}", previous == null ? "" : "Cambio", "is-header");

            AddRow("Ángulo",        "0.#",  "°",    shot.AngleDegrees,      previous?.AngleDegrees);
            AddRow("Velocidad",     "0.#",  " m/s", shot.InitialVelocity,   previous?.InitialVelocity);
            AddRow("Distancia",     "0.0",  " m",   shot.RangeM,            previous?.RangeM);
            AddRow("Altura ganada", "0.0",  " m",   shot.MaxHeightM,        previous?.MaxHeightM);
            AddRow("Tiempo",        "0.00", " s",   shot.FlightTimeSeconds, previous?.FlightTimeSeconds);
            AddRow("Cajas",         "0",    "",     shot.BoxesHit,          previous?.BoxesHit);
        }

        private void AddRow(string caption, string format, string unit, float value, float? previous)
        {
            string change = "";
            if (previous.HasValue)
            {
                change = Numbers.Of(value - previous.Value, $"+{format};-{format};0");
                if (change.Trim('+', '-', '0', ',').Length == 0) change = "=";
            }
            AddRow(caption, previous.HasValue ? Numbers.Of(previous.Value, format) + unit : "", Numbers.Of(value, format) + unit, change);
        }

        private void AddRow(string caption, string previous, string current, string change, string className = null)
        {
            var row = new VisualElement();
            row.AddToClassList("result-row");
            if (className != null) row.AddToClassList(className);
            AddCell(row, caption,  "cell-caption");
            AddCell(row, previous, "cell-previous");
            AddCell(row, current,  "cell-current");
            AddCell(row, change,   "cell-change");
            _table.Add(row);
        }

        private static void AddCell(VisualElement row, string text, string className)
        {
            var cell = new Label(text);
            cell.AddToClassList(className);
            row.Add(cell);
        }

        private void SetLegend(string current, bool isForecast, string previous)
        {
            _currentLegend.text = current;
            _currentSwatch.EnableInClassList("is-forecast", isForecast);
            _previousLegend.text = previous ?? "";
            _previousLegend.parent.style.display = previous == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>Pasa el recorrido a (distancia a la boca, altura), con los puntos justos para dibujarlo.</summary>
        private static Vector2[] Simplify(IReadOnlyList<Vector3> path)
        {
            int count  = Mathf.Min(path.Count, CurvePoints);
            var points = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p = path[count == 1 ? 0 : Mathf.RoundToInt(i * (path.Count - 1f) / (count - 1f))];
                points[i] = new Vector2(p.x - path[0].x, p.y);
            }
            return points;
        }
    }
}
