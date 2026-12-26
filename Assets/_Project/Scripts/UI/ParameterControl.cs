using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Un parámetro numérico: campo de texto "{name}-field" y, si existen en el UXML, el deslizador
    /// "{name}-slider" y los botones "{name}-minus" y "{name}-plus". Todo valor se limita al rango.
    /// </summary>
    public class ParameterControl
    {
        private const long HoldDelayMs    = 350;
        private const long HoldIntervalMs = 60;

        private readonly TextField   _field;
        private readonly ScaleSlider _slider;
        private readonly Action      _onChanged;
        private readonly string      _format;
        private readonly float       _min;
        private readonly float       _max;

        private float _value;

        /// <param name="format">Formato del campo. "0" además redondea a enteros.</param>
        public ParameterControl(VisualElement root, string name, float min, float max, float initial,
                                Action onChanged, string format = "0.##")
        {
            _min       = min;
            _max       = max;
            _format    = format;
            _onChanged = onChanged;

            _field = root.Q<TextField>($"{name}-field") ?? throw new ArgumentException($"Falta {name}-field");
            _field.isDelayed = true; // avisa al confirmar (Enter o perder el foco), no en cada tecla
            _field.RegisterValueChangedCallback(e => Change(Numbers.TryParse(e.newValue, out float v) ? v : _value));

            // Enter confirma y suelta el campo. Una letra también lo suelta: es para mover la cámara, no un número.
            _field.RegisterCallback<KeyDownEvent>(e =>
            {
                bool isLetter = char.IsLetter(e.character) && !e.ctrlKey && !e.commandKey;
                if (isLetter)
                {
                    e.StopPropagation();
                    _field.focusController.IgnoreEvent(e);
                }
                if (isLetter || e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape)
                    _field.schedule.Execute(() => (_field.focusController?.focusedElement as VisualElement)?.Blur());
            }, TrickleDown.TrickleDown);

            _slider = root.Q<ScaleSlider>($"{name}-slider");
            if (_slider != null)
            {
                _slider.SetRange(min, max);
                _slider.Dragged += Change;
            }

            root.Q<RepeatButton>($"{name}-minus")?.SetAction(() => Change(Mathf.Ceil(_value) - 1f), HoldDelayMs, HoldIntervalMs);
            root.Q<RepeatButton>($"{name}-plus")?.SetAction(() => Change(Mathf.Floor(_value) + 1f), HoldDelayMs, HoldIntervalMs);

            Value = initial;
        }

        /// <summary>Valor actual. Asignarlo actualiza los controles sin avisar del cambio.</summary>
        public float Value
        {
            get => _value;
            set
            {
                _value = Mathf.Clamp(value, _min, _max);
                if (_format == "0") _value = Mathf.Round(_value);
                _field.SetValueWithoutNotify(Numbers.Of(_value, _format));
                if (_slider != null) _slider.Value = _value;
            }
        }

        public int IntValue => Mathf.RoundToInt(_value);

        private void Change(float value)
        {
            float before = _value;
            Value = value;
            if (!Mathf.Approximately(before, _value)) _onChanged();
        }
    }
}
