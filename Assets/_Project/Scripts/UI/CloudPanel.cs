using System;
using BallisticSimulator.Core;
using BallisticSimulator.Data.Persistence;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>Sección de la nube: guarda y recupera los parámetros del tiro.</summary>
    public class CloudPanel : IDisposable
    {
        private readonly SimulationManager _sim;
        private readonly Button _save;
        private readonly Button _load;
        private readonly Label  _status;
        private readonly Label  _summary;

        private bool _loading;

        /// <summary>Se cargaron parámetros guardados: hay que volver a leerlos del modelo.</summary>
        public event Action Loaded;

        public CloudPanel(VisualElement hud, SimulationManager sim)
        {
            _sim     = sim;
            _save    = hud.Q<Button>("btn-cloud-save");
            _load    = hud.Q<Button>("btn-cloud-load");
            _status  = hud.Q<Label>("lbl-cloud-status");
            _summary = hud.Q<Label>("sum-cloud");

            _save.clicked += () => Run("Guardando…", loading: false);
            _load.clicked += () => Run("Cargando…", loading: true);

            _sim.OnCloudOperationCompleted += HandleCompleted;
            UgsInitializer.OnReady         += ShowConnection;

            if (UgsInitializer.IsReady) ShowConnection(true);
            else SetStatus("Conectando…", "Conectando…", enabled: false);
        }

        public void Dispose()
        {
            _sim.OnCloudOperationCompleted -= HandleCompleted;
            UgsInitializer.OnReady         -= ShowConnection;
        }

        private void Run(string message, bool loading)
        {
            _loading = loading;
            SetStatus(message, message, enabled: false);
            if (loading) _sim.LoadFromCloud();
            else         _sim.SaveToCloud();
        }

        private void HandleCompleted(bool success)
        {
            string message =
                success  ? (_loading ? "Parámetros cargados" : "Parámetros guardados") :
                _loading ? "No hay nada guardado o falló la conexión" :
                           "No se pudo guardar";
            SetStatus(message, "Conectado", enabled: true);
            if (success && _loading) Loaded?.Invoke();
        }

        private void ShowConnection(bool ready)
        {
            string text = ready ? "Conectado" : "Sin conexión";
            SetStatus(text, text, ready);
        }

        private void SetStatus(string status, string summary, bool enabled)
        {
            _status.text  = status;
            _summary.text = summary;
            _save.SetEnabled(enabled);
            _load.SetEnabled(enabled);
        }
    }
}
