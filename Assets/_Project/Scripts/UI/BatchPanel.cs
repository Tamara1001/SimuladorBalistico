using System.Collections.Generic;
using BallisticSimulator.Core;
using BallisticSimulator.Data;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>Sección del lote: combina ángulos y velocidades, y resume el resultado.</summary>
    public class BatchPanel
    {
        private const string Whole = "0.#";

        private readonly SimulationManager _sim;
        private readonly ParameterControl  _angleMin, _angleMax, _angleStep, _velMin, _velMax, _velStep;
        private readonly Button _run;
        private readonly Label  _status;
        private readonly Label  _summary;

        public BatchPanel(VisualElement hud, SimulationManager sim)
        {
            _sim     = sim;
            _status  = hud.Q<Label>("lbl-batch-status");
            _summary = hud.Q<Label>("sum-batch");
            _run     = hud.Q<Button>("btn-batch-run");

            _angleMin  = new ParameterControl(hud, "batch-angle-min",  0f,   90f,  10f, RefreshPlan, Whole);
            _angleMax  = new ParameterControl(hud, "batch-angle-max",  0f,   90f,  80f, RefreshPlan, Whole);
            _angleStep = new ParameterControl(hud, "batch-angle-step", 0.5f, 90f,  10f, RefreshPlan, Whole);
            _velMin    = new ParameterControl(hud, "batch-vel-min",    10f,  500f, 40f, RefreshPlan, Whole);
            _velMax    = new ParameterControl(hud, "batch-vel-max",    10f,  500f, 40f, RefreshPlan, Whole);
            _velStep   = new ParameterControl(hud, "batch-vel-step",   0.5f, 500f, 10f, RefreshPlan, Whole);

            _run.clicked += Run;
            RefreshPlan();
        }

        /// <summary>Muestra cuántos disparos hará el lote, o por qué no se puede correr.</summary>
        private void RefreshPlan()
        {
            int total = SimulationManager.CountSteps(_angleMin.Value, _angleMax.Value, _angleStep.Value) *
                        SimulationManager.CountSteps(_velMin.Value, _velMax.Value, _velStep.Value);

            string problem =
                _angleMin.Value > _angleMax.Value || _velMin.Value > _velMax.Value ? "El mínimo supera al máximo" :
                total > SimulationManager.MaxBatchShots ? $"{total} tiros: el máximo es {SimulationManager.MaxBatchShots}" :
                null;

            string plan = total == 1 ? "1 disparo" : $"{total} disparos";
            _run.SetEnabled(problem == null);
            _status.text  = problem ?? plan;
            _summary.text = problem == null ? plan : "Revisar";
        }

        private void Run()
        {
            _sim.StartBatchTest(
                _angleMin.Value, _angleMax.Value, _angleStep.Value,
                _velMin.Value, _velMax.Value, _velStep.Value,
                (done, total) => _summary.text = _status.text = $"{done} de {total}");
        }

        /// <summary>Resume los últimos <paramref name="count"/> disparos de la sesión.</summary>
        public void ShowResult(int count)
        {
            IReadOnlyList<ShotData> shots = _sim.Shots;
            int      hits = 0;
            ShotData best = null;
            for (int i = shots.Count - count; i < shots.Count; i++)
            {
                if (!shots[i].ImpactHit) continue;
                hits++;
                if (best == null || shots[i].BoxesHit > best.BoxesHit) best = shots[i];
            }

            _summary.text = $"{hits} de {count} acertaron";
            _status.text  = best == null
                ? "Ninguno acertó"
                : $"Mejor: {Numbers.Of(best.AngleDegrees, "0.#")}° a {Numbers.Of(best.InitialVelocity, "0.#")} m/s";
        }
    }
}
