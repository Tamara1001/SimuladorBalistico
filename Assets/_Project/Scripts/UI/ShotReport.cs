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
            _table          = hud.Q("result-table");
            _forecast       = hud.Q("forecast");
        }

        // ── Antes de disparar ─────────────────────────────────────────────────────

        /// <param name="muzzle">Boca del cañón: metros por delante del eje y altura.</param>
        public void ShowForecast(BallisticParameters shot, Vector2 muzzle, TargetGridConfig wall)
        {
            float angle = shot.AngleDegrees, v0 = shot.InitialVelocity, g = shot.Gravity;

            var origin = new Vector3(muzzle.x, muzzle.y, 0f);
            Vector2[] curve = System.Array.ConvertAll(
                BulletPhysics.ComputeTrajectoryPoints(origin, angle, v0, g, 0f, CurvePoints), p => (Vector2)p);

            float vx     = v0 * Mathf.Cos(angle * Mathf.Deg2Rad);
            float ground = BulletPhysics.FlightTimeToGround(angle, v0, g, muzzle.y);
            float toWall = TimeToWall(origin, angle, v0, g, vx, wall);
            bool  hits   = toWall < ground;
            float end    = hits ? toWall : ground;
            Vector3 last = BulletPhysics.Position(origin, angle, v0, g, end);

            if (hits) curve = CutAt(curve, last);

            // Si choca con la pared antes del punto más alto, cuenta solo lo que llegó a subir.
            bool  reachesApex = BulletPhysics.TimeToApex(angle, v0, g) <= end;
            float rise        = reachesApex ? BulletPhysics.MaxHeight(angle, v0, g) : last.y - muzzle.y;
            float speed       = BulletPhysics.Speed(angle, v0, g, end);

            SetForecast("height", "Altura ganada", Numbers.Of(rise) + " m");
            SetForecast("time", hits ? "Tiempo al blanco" : "Tiempo de vuelo", Numbers.Of(end, "0.00") + " s");
            SetForecast("end", "Velocidad final", Numbers.Of(speed) + " m/s");
            float mass = shot.BulletMassG / 1000f;
            SetForecast("blow", hits ? DescribeBlow(mass, speed, wall.BoxMass) : "Energía", DescribeEnergy(0.5f * mass * speed * speed));

            SetTitle("Previsto", "",
                hits                  ? $"Pega en las cajas a {Numbers.Of(last.y)} m de altura" :
                last.x < wall.Distance ? $"Cae corto, a {Numbers.Of(last.x)} m" :
                                        $"Pasa por encima y cae a {Numbers.Of(last.x)} m");

            _profile.SetWall(wall.Distance, wall.BoxSize, wall.Rows, wall.Depth);
            _profile.ShowForecast(curve, _lastPath, angle, hits);
            SetLegend("Previsto", isForecast: true, _lastShot != null ? $"N.º {_lastShot.ShotId}" : null);
        }

        /// <summary>Segundos hasta tocar la pared, de frente o cayendo sobre ella. Infinito si no la toca.</summary>
        private static float TimeToWall(Vector3 origin, float angle, float v0, float g, float vx, TargetGridConfig wall)
        {
            if (wall.TotalBoxes == 0 || vx < 0.001f) return float.PositiveInfinity;
            float near = wall.Distance - wall.BoxSize * 0.5f;
            float far  = near + wall.Depth * wall.BoxSize;
            float top  = wall.Rows * wall.BoxSize;

            float toFront = (near - origin.x) / vx;
            if (BulletPhysics.Position(origin, angle, v0, g, toFront).y <= top) return toFront;

            // Pasa por arriba del frente: ¿cae sobre las cajas de atrás?
            float vy    = v0 * Mathf.Sin(angle * Mathf.Deg2Rad);
            float under = vy * vy + 2f * g * (origin.y - top);
            if (under < 0f) return float.PositiveInfinity;
            float toTop = (vy + Mathf.Sqrt(under)) / g;
            return origin.x + vx * toTop <= far ? toTop : float.PositiveInfinity;
        }

        /// <summary>Qué tan fuerte es el golpe, por la velocidad que tomaría una sola caja.</summary>
        private static string DescribeBlow(float mass, float speed, float boxMass)
        {
            float boxSpeed = mass * speed / (mass + boxMass);
            return boxSpeed < 0.6f ? "Golpe muy débil" :
                   boxSpeed < 2.5f ? "Golpe suave" :
                   boxSpeed < 9f   ? "Golpe fuerte" :
                                     "Golpe demoledor";
        }

        private static string DescribeEnergy(float joules) =>
            joules >= 10000f ? Numbers.Of(joules / 1000f, "#,0") + " kJ" : Numbers.Of(joules, joules < 10f ? "0.0" : "#,0") + " J";

        /// <summary>Recorta la curva en <paramref name="end"/>, que está sobre ella.</summary>
        private static Vector2[] CutAt(Vector2[] curve, Vector2 end)
        {
            int next = System.Array.FindIndex(curve, p => p.x >= end.x);
            if (next <= 0) return curve;

            var cut = new Vector2[next + 1];
            System.Array.Copy(curve, cut, next);
            cut[next] = end;
            return cut;
        }

        private void SetForecast(string name, string caption, string value)
        {
            _forecast.Q<Label>($"forecast-{name}-caption").text = caption;
            _forecast.Q<Label>($"forecast-{name}").text         = value;
        }

        // ── Después de disparar ───────────────────────────────────────────────────

        public void ShowShot(ShotData shot, IReadOnlyList<Vector3> path, float cannonX)
        {
            ShotData previous = _lastShot;
            _beforeLastPath = _lastPath;
            _lastPath       = Simplify(path, cannonX);
            _lastShot       = shot;

            _profile.ShowShot(_lastPath, _beforeLastPath, shot.AngleDegrees, shot.ImpactHit);
            SetLegend($"N.º {shot.ShotId}", isForecast: false, previous != null ? $"N.º {previous.ShotId}" : null);

            SetTitle(shot.ImpactHit ? "Impacto" : "Sin impacto", shot.ImpactHit ? "is-hit" : "is-miss", Describe(shot));
            FillTable(shot, previous);
        }

        /// <summary>Dibuja un tiro del lote junto a los anteriores.</summary>
        public void ShowBatchShot(ShotData shot, IReadOnlyList<Vector3> path, float cannonX, int hits, int count)
        {
            Vector2[] curve = Simplify(path, cannonX);
            _profile.ShowBatchShot(curve, shot.AngleDegrees, shot.ImpactHit);
            SetLegend($"{Numbers.Of(shot.AngleDegrees, "0.#")}° a {Numbers.Of(shot.InitialVelocity, "0.#")} m/s", isForecast: false, null);
            SetTitle("Lote", "", $"{hits} de {count} tiros aciertan");
        }

        public void ClearBatch() => _profile.ClearBatch();

        private void SetTitle(string title, string className, string detail)
        {
            _title.text  = title;
            _detail.text = detail;
            _title.EnableInClassList("is-hit",  className == "is-hit");
            _title.EnableInClassList("is-miss", className == "is-miss");
        }

        private static string Describe(ShotData shot)
        {
            if (shot.ImpactHit && shot.BoxesDown == 0)
                return "Pegó, pero no movió ninguna caja. Probá con más masa o velocidad";
            if (shot.ImpactHit)
                return $"Movió {shot.BoxesDown} de {shot.BoxCount} cajas, a {Numbers.Of(shot.RelativeVelocity)} m/s";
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
            AddRow("Golpeadas",     "0",    "",     shot.BoxesHit,          previous?.BoxesHit);
            AddRow("Movidas",       "0",    "",     shot.BoxesDown,         previous?.BoxesDown);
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

        /// <summary>Pasa el recorrido a (distancia al cañón, altura), con los puntos justos para dibujarlo.</summary>
        private static Vector2[] Simplify(IReadOnlyList<Vector3> path, float cannonX)
        {
            int count  = Mathf.Min(path.Count, CurvePoints);
            var points = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p = path[count == 1 ? 0 : Mathf.RoundToInt(i * (path.Count - 1f) / (count - 1f))];
                points[i] = new Vector2(p.x - cannonX, p.y);
            }
            return points;
        }
    }
}
