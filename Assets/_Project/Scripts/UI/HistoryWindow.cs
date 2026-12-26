using System.Collections.Generic;
using System.Threading.Tasks;
using BallisticSimulator.Core;
using BallisticSimulator.Data;
using BallisticSimulator.Data.Persistence;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>Tabla de disparos: los de esta sesión o los guardados en la nube.</summary>
    public class HistoryWindow
    {
        private const string SelectedClass = "is-selected";
        private const int    MaxRows       = 200;

        private readonly VisualElement _window;
        private readonly VisualElement _rows;
        private readonly Label         _message;
        private readonly Button        _sessionTab;
        private readonly Button        _cloudTab;

        private bool _showingCloud;

        public HistoryWindow(VisualElement hud)
        {
            _window     = hud.Q("history-window");
            _rows       = _window.Q("history-rows");
            _message    = _window.Q<Label>("history-message");
            _sessionTab = _window.Q<Button>("btn-history-session");
            _cloudTab   = _window.Q<Button>("btn-history-cloud");

            _sessionTab.clicked += ShowSession;
            _cloudTab.clicked   += () => _ = ShowCloudAsync();
            _window.Q<Button>("btn-history-close").clicked += Close;
            Close();
        }

        public bool IsOpen => _window.style.display == DisplayStyle.Flex;

        public void Open()
        {
            _window.style.display = DisplayStyle.Flex;
            ShowSession();
        }

        public void Close() => _window.style.display = DisplayStyle.None;

        private void ShowSession()
        {
            SelectTab(cloud: false);
            Fill(SimulationManager.Instance.Shots, "Todavía no hay disparos en esta sesión.");
        }

        private async Task ShowCloudAsync()
        {
            SelectTab(cloud: true);
            Fill(null, UgsInitializer.IsReady ? "Cargando…" : "Sin conexión con la nube.");
            if (!UgsInitializer.IsReady) return;

            List<ShotData> history = await SimulationManager.Instance.LoadHistoryFromCloudAsync();
            if (!_showingCloud) return; // cambió de pestaña mientras cargaba

            Fill(history, history == null
                ? "No se pudo leer el historial. Probá de nuevo en un momento."
                : "Todavía no hay disparos guardados en la nube.");
        }

        private void SelectTab(bool cloud)
        {
            _showingCloud = cloud;
            _sessionTab.EnableInClassList(SelectedClass, !cloud);
            _cloudTab.EnableInClassList(SelectedClass, cloud);
        }

        private void Fill(IReadOnlyList<ShotData> shots, string emptyMessage)
        {
            _rows.Clear();
            bool empty = shots == null || shots.Count == 0;
            _message.text          = empty ? emptyMessage : "";
            _message.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
            if (empty) return;

            // Del más nuevo al más viejo.
            for (int i = shots.Count - 1; i >= 0 && _rows.childCount < MaxRows; i--)
                _rows.Add(CreateRow(shots[i]));
        }

        private static VisualElement CreateRow(ShotData shot)
        {
            var row = new VisualElement();
            row.AddToClassList("table-row");
            row.EnableInClassList("is-hit", shot.ImpactHit);

            AddCell(row, $"{shot.ShotId}");
            AddCell(row, Numbers.Of(shot.AngleDegrees, "0.#") + "°");
            AddCell(row, Numbers.Of(shot.InitialVelocity, "0.#") + " m/s");
            AddCell(row, Numbers.Of(shot.BulletMassGrams / 1000f, "0.###") + " kg");
            AddCell(row, Numbers.Of(shot.RangeM) + " m");
            AddCell(row, shot.ImpactHit ? "Impacto" : "Sin impacto");
            AddCell(row, $"{shot.BoxesHit}");
            return row;
        }

        private static void AddCell(VisualElement row, string text)
        {
            var cell = new Label(text);
            cell.AddToClassList("table-cell");
            row.Add(cell);
        }
    }
}
