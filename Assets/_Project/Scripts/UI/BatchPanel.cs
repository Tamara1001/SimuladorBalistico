using System;
using BallisticSimulator.Core;
using BallisticSimulator.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Sección del lote: dispara muchas veces cambiando el ángulo, la velocidad o los dos, y muestra qué
    /// combinación movió más cajas. Lo que no cambia usa el valor actual del panel.
    /// </summary>
    public class BatchPanel
    {
        private const string Whole         = "0.#";
        private const string SelectedClass = "is-selected";
        private const string Hint          = "Tocá un tiro para usarlo";

        private readonly SimulationManager   _sim;
        private readonly Action<float, float> _use;
        private readonly ParameterControl    _angleMin, _angleMax, _angleStep, _velMin, _velMax, _velStep;
        private readonly VisualElement       _angleRow, _velocityRow, _foot;
        private readonly Button              _byAngle, _byVelocity, _byBoth, _run, _best;
        private readonly BatchMap            _map;
        private readonly Label               _status, _summary, _hint;

        private bool _variesAngle    = true;
        private bool _variesVelocity;

        /// <param name="use">Lleva al panel el ángulo y la velocidad elegidos.</param>
        public BatchPanel(VisualElement hud, SimulationManager sim, Action<float, float> use)
        {
            _sim         = sim;
            _use         = use;
            _status      = hud.Q<Label>("lbl-batch-status");
            _summary     = hud.Q<Label>("sum-batch");
            _hint        = hud.Q<Label>("lbl-batch-hint");
            _foot        = hud.Q("batch-foot");
            _angleRow    = hud.Q("sweep-angle");
            _velocityRow = hud.Q("sweep-vel");
            _byAngle     = hud.Q<Button>("batch-by-angle");
            _byVelocity  = hud.Q<Button>("batch-by-velocity");
            _byBoth      = hud.Q<Button>("batch-by-both");
            _run         = hud.Q<Button>("btn-batch-run");
            _best        = hud.Q<Button>("btn-batch-best");
            _map         = hud.Q<BatchMap>("batch-map");

            _angleMin  = new ParameterControl(hud, "batch-angle-min",  0f,   90f,  10f,  Refresh, Whole);
            _angleMax  = new ParameterControl(hud, "batch-angle-max",  0f,   90f,  60f,  Refresh, Whole);
            _angleStep = new ParameterControl(hud, "batch-angle-step", 0.5f, 90f,  5f,   Refresh, Whole);
            _velMin    = new ParameterControl(hud, "batch-vel-min",    10f,  500f, 10f,  Refresh, Whole);
            _velMax    = new ParameterControl(hud, "batch-vel-max",    10f,  500f, 40f,  Refresh, Whole);
            _velStep   = new ParameterControl(hud, "batch-vel-step",   0.5f, 500f, 5f,   Refresh, Whole);

            _byAngle.clicked    += () => Vary(true, false);
            _byVelocity.clicked += () => Vary(false, true);
            _byBoth.clicked     += () => Vary(true, true);
            _run.clicked        += RunOrStop;
            _best.clicked       += () => Use(_map.Best);
            _map.Picked         += Use;
            _map.Hovered        += shot => _hint.text = shot == null ? Hint : Describe(shot);

            ShowMap(false);
            Vary(true, false);
        }

        public int Fired => _map.Filled;
        public int Hits  => _map.Hits;

        private void Vary(bool angle, bool velocity)
        {
            _variesAngle    = angle;
            _variesVelocity = velocity;
            _byAngle.EnableInClassList(SelectedClass, angle && !velocity);
            _byVelocity.EnableInClassList(SelectedClass, velocity && !angle);
            _byBoth.EnableInClassList(SelectedClass, angle && velocity);
            _angleRow.style.display    = angle ? DisplayStyle.Flex : DisplayStyle.None;
            _velocityRow.style.display = velocity ? DisplayStyle.Flex : DisplayStyle.None;
            Refresh();
        }

        private int Angles     => _variesAngle ? SimulationManager.CountSteps(_angleMin.Value, _angleMax.Value, _angleStep.Value) : 1;
        private int Velocities => _variesVelocity ? SimulationManager.CountSteps(_velMin.Value, _velMax.Value, _velStep.Value) : 1;

        /// <summary>Muestra cuántos disparos hará el lote, o por qué no se puede correr.</summary>
        public void Refresh()
        {
            bool running = _sim.IsBatchRunning;
            _run.text = running ? "Detener" : "Ejecutar";
            _run.EnableInClassList("is-primary", !running);
            _best.SetEnabled(!running && _map.Best != null);
            if (running) { _run.SetEnabled(true); return; }

            int total = Angles * Velocities;
            string problem =
                total == 0 ? "El «de» supera al «a»" :
                total > SimulationManager.MaxBatchShots ? $"{total} tiros: máximo {SimulationManager.MaxBatchShots}" :
                null;

            string fixedValue =
                _variesAngle && _variesVelocity ? "" :
                _variesAngle ? $" a {Numbers.Of(_sim.Params.InitialVelocity, Whole)} m/s" :
                               $" a {Numbers.Of(_sim.Params.AngleDegrees, Whole)}°";

            _run.SetEnabled(problem == null);
            _status.text  = problem ?? (total == 1 ? "1 tiro" : $"{total} tiros") + fixedValue;
            _summary.text = problem == null ? $"{total} tiros" : "Revisar";
        }

        private void RunOrStop()
        {
            if (_sim.IsBatchRunning) { _sim.Reset(); return; }

            float angleMin = _variesAngle ? _angleMin.Value : _sim.Params.AngleDegrees;
            float angleMax = _variesAngle ? _angleMax.Value : angleMin;
            float velMin   = _variesVelocity ? _velMin.Value : _sim.Params.InitialVelocity;
            float velMax   = _variesVelocity ? _velMax.Value : velMin;

            _map.Begin(Angles, angleMin, _angleStep.Value, Velocities, velMin, _velStep.Value);
            _hint.text = Hint;
            ShowMap(true);
            _sim.StartBatchTest(angleMin, angleMax, _angleStep.Value, velMin, velMax, _velStep.Value,
                (done, total) => _summary.text = _status.text = $"{done} de {total}");
        }

        private void ShowMap(bool visible) =>
            _map.style.display = _foot.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Anota un disparo del lote en curso.</summary>
        public void Record(ShotData shot) => _map.Add(shot);

        /// <summary>Resume el lote terminado.</summary>
        public void ShowResult(int count)
        {
            _summary.text = $"{_map.Hits} de {count} aciertan";
            _status.text  = _map.Best == null ? "Ninguno acertó" : "Mejor: " + Describe(_map.Best);
        }

        private void Use(ShotData shot)
        {
            if (shot != null && !_sim.IsBatchRunning) _use(shot.AngleDegrees, shot.InitialVelocity);
        }

        private static string Describe(ShotData shot) =>
            $"{Numbers.Of(shot.AngleDegrees, Whole)}° a {Numbers.Of(shot.InitialVelocity, Whole)} m/s, " +
            (!shot.ImpactHit ? "no acierta" : shot.BoxesDown == 1 ? "mueve 1 caja" : $"mueve {Mathf.Max(0, shot.BoxesDown)} cajas");
    }
}
