using BallisticSimulator.Challenges;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>Ventana con los desafíos y su estado. La fila que la abre muestra cuántos van.</summary>
    public class ChallengeWindow
    {
        private readonly VisualElement _window;
        private readonly VisualElement _list;
        private readonly Label         _summary;

        public ChallengeWindow(VisualElement hud)
        {
            _window     = hud.Q("challenge-window");
            _list       = hud.Q("challenge-list");
            _summary    = hud.Q<Label>("sum-challenges");
            hud.Q<Button>("btn-challenges-close").clicked += Close;
            Close();
            Refresh();
        }

        public bool IsOpen => _window.style.display == DisplayStyle.Flex;

        public void Open()  => _window.style.display = DisplayStyle.Flex;
        public void Close() => _window.style.display = DisplayStyle.None;

        public void Refresh()
        {
            _summary.text = $"{ChallengeTracker.CompletedCount} de {Challenge.All.Count}";
            _list.Clear();
            foreach (Challenge challenge in Challenge.All)
            {
                bool done = ChallengeTracker.IsCompleted(challenge);

                var row = new VisualElement();
                row.AddToClassList("challenge");
                row.EnableInClassList("is-done", done);

                var text = new VisualElement();
                text.AddToClassList("challenge-text");
                text.Add(CreateLabel(challenge.Title, "challenge-title"));
                text.Add(CreateLabel(challenge.Goal, "challenge-goal"));
                row.Add(text);
                row.Add(CreateLabel(done ? "Cumplido" : "Pendiente", "challenge-state"));
                _list.Add(row);
            }
        }

        private static Label CreateLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }
    }
}
