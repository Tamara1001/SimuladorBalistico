using BallisticSimulator.Challenges;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>Ventana con los desafíos y su estado. El botón que la abre muestra cuántos van.</summary>
    public class ChallengeWindow
    {
        private readonly VisualElement _window;
        private readonly VisualElement _list;
        private readonly Button        _openButton;

        public ChallengeWindow(VisualElement hud)
        {
            _window     = hud.Q("challenge-window");
            _list       = hud.Q("challenge-list");
            _openButton = hud.Q<Button>("btn-challenges");
            hud.Q<Button>("btn-challenges-close").clicked += Close;
            Close();
            Refresh();
        }

        public bool IsOpen => _window.style.display == DisplayStyle.Flex;

        public void Open()  => _window.style.display = DisplayStyle.Flex;
        public void Close() => _window.style.display = DisplayStyle.None;

        public void Refresh()
        {
            _openButton.text = $"Desafíos {ChallengeTracker.CompletedCount}/{Challenge.All.Count}";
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
