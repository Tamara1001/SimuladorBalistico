using System;
using System.Collections.Generic;
using System.Linq;
using BallisticSimulator.Camera;
using BallisticSimulator.Challenges;
using BallisticSimulator.Core;
using BallisticSimulator.Data;
using BallisticSimulator.Effects;
using BallisticSimulator.Physics;
using BallisticSimulator.Targets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Vista principal, la «tabla de tiro». Traduce la UI a acciones del SimulationManager y refleja su estado.
    ///
    /// El estado se publica como una clase en la raíz (state-setup, state-firing…), y el USS decide
    /// qué se muestra y qué se retrae en cada uno.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class SidePanelUI : MonoBehaviour
    {
        private const string CustomPreset    = "Personalizado";
        private const string OpenClass       = "is-open";
        private const long   WallRebuildMs   = 60;
        private const long   ToastMs         = 3200;
        private const long   PanelsSlideMs   = 260; // igual que la transición del USS

        [Header("Presets de munición")]
        [SerializeField] private BulletPreset[] _presets;

        [Header("Escena")]
        [SerializeField] private TargetSpawner    _targetSpawner;
        [SerializeField] private BulletPiPCamera  _pipCamera;
        [SerializeField] private ShotEffects      _effects;
        [SerializeField] private ChallengeTracker _challenges;

        private SimulationManager _sim;
        private GameStateManager  _state;
        private VisualElement     _root;
        private VisualElement     _hud;
        private VisualElement     _column;
        private VisualElement     _strip;

        // Parámetros
        private DropdownField    _preset;
        private ParameterControl _angle, _velocity, _mass, _radius, _gravity, _timeScale;
        private ParameterControl _rows, _cols, _depth, _boxSize, _boxMass, _boxDistance;
        private IVisualElementScheduledItem _wallRebuild;

        // Acciones y lecturas
        private Button _fireButton, _pauseButton, _stepButton, _resetButton;
        private Label  _status, _toast;
        private Label  _flightTime, _flightDistance, _flightHeight, _flightSpeed;
        private IVisualElementScheduledItem _toastHide;
        private IVisualElementScheduledItem _viewportUpdate;

        // Partes con lógica propia
        private ShotReport      _report;
        private BatchPanel      _batch;
        private CloudPanel      _cloud;
        private HistoryWindow   _history;
        private ChallengeWindow _challengeWindow;

        private readonly List<(Button header, VisualElement body)> _sections = new List<(Button, VisualElement)>();

        // ── Unity ─────────────────────────────────────────────────────────────────

        // Start y no OnEnable: para entonces todos los singletons de la escena ya existen.
        private void Start()
        {
            _sim    = SimulationManager.Instance;
            _state  = GameStateManager.Instance;
            _root   = GetComponent<UIDocument>().rootVisualElement;
            _hud    = _root.Q("hud-root");
            _column = _hud.Q("column");
            _strip  = _hud.Q("strip");

            // Unity cuelga los menús desplegables de la raíz del panel, fuera del alcance de los estilos del documento.
            for (int i = 0; i < _root.styleSheets.count; i++)
                _root.panel.visualTree.styleSheets.Add(_root.styleSheets[i]);

            _report          = new ShotReport(_hud);
            _batch           = new BatchPanel(_hud, _sim);
            _cloud           = new CloudPanel(_hud, _sim);
            _history         = new HistoryWindow(_hud);
            _challengeWindow = new ChallengeWindow(_hud);

            BindParameters();
            BindActions();
            BindSections();
            BindOptions();
            BindFlight();
            PrepareInput();

            _sim.OnShotCompleted      += HandleShotCompleted;
            _sim.OnBoxHitCountChanged += HandleBoxCount;
            _sim.OnBatchCompleted     += _batch.ShowResult;
            _cloud.Loaded             += ReadParameters;
            _challenges.OnCompleted   += HandleChallengeCompleted;
            _state.OnStateChanged.AddListener(ShowState);
            _hud.RegisterCallback<GeometryChangedEvent>(_ => UpdateViewport());

            ReadParameters();
            ApplyWall();
            ShowState(_state.CurrentState);
        }

        private void OnDestroy()
        {
            CameraInput.PointerOverUI = false;
            CameraInput.TypingInUI    = false;
            CameraInput.Viewport      = new Rect(0f, 0f, 1f, 1f);

            if (_cloud == null) return;
            _cloud.Dispose();
            _sim.OnShotCompleted      -= HandleShotCompleted;
            _sim.OnBoxHitCountChanged -= HandleBoxCount;
            _sim.OnBatchCompleted     -= _batch.ShowResult;
            _challenges.OnCompleted   -= HandleChallengeCompleted;
            _state.OnStateChanged.RemoveListener(ShowState);
        }

        private void Update()
        {
            CameraInput.PointerOverUI = IsPointerOverUI();
            CameraInput.TypingInUI    = _root.focusController?.focusedElement != null;
            if (!CameraInput.TypingInUI) ReadShortcuts();
            if (_state.IsFiring || _state.IsPaused) UpdateFlight();
        }

        // ── Entrada ───────────────────────────────────────────────────────────────

        private void PrepareInput()
        {
            // El menú del desplegable se crea en la raíz, fuera de hud-root: necesita los mismos estilos.
            for (int i = 0; i < _hud.styleSheets.count; i++) _root.styleSheets.Add(_hud.styleSheets[i]);

            // Solo los campos de texto toman el foco: así el teclado queda libre para la cámara.
            _hud.Query<VisualElement>()
                .Where(e => e is Button || e is RepeatButton || e is Toggle || e is DropdownField || e is ScrollView)
                .ForEach(e => e.focusable = false);

            // Un clic en la escena suelta el campo que se estaba editando.
            _root.pickingMode = PickingMode.Ignore;
            _root.panel.visualTree.RegisterCallback<PointerDownEvent>(_ =>
            {
                if (!IsPointerOverUI()) (_root.focusController.focusedElement as VisualElement)?.Blur();
            }, TrickleDown.TrickleDown);

            _hud.Query<Button>().ForEach(b => b.clicked += _effects.PlayClick);
        }

        private bool IsPointerOverUI()
        {
            if (Mouse.current == null || _root.panel == null) return false;
            Vector2 mouse = Mouse.current.position.ReadValue();
            mouse.y = Screen.height - mouse.y;
            return _root.panel.Pick(RuntimePanelUtils.ScreenToPanel(_root.panel, mouse)) != null;
        }

        private void ReadShortcuts()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                _history.Close();
                _challengeWindow.Close();
            }
            else if (_history.IsOpen || _challengeWindow.IsOpen) return;
            else if (kb.spaceKey.wasPressedThisFrame) _sim.Fire();
            else if (kb.pKey.wasPressedThisFrame)     _sim.TogglePause();
            else if (kb.rKey.wasPressedThisFrame)     _sim.Reset();
        }

        // ── Parámetros ────────────────────────────────────────────────────────────

        private void BindParameters()
        {
            BallisticParameters p    = _sim.Params;
            TargetGridConfig    wall = _targetSpawner.Config;

            _angle     = new ParameterControl(_hud, "angle",     0f,   90f,    p.AngleDegrees,    PushAngle, "0.#");
            _velocity  = new ParameterControl(_hud, "velocity",  10f,  500f,   p.InitialVelocity, PushAmmo,  "0.#");
            _mass      = new ParameterControl(_hud, "mass",      0.5f, 25000f, p.BulletMassG,     PushAmmo,  "#,0.#");
            _radius    = new ParameterControl(_hud, "radius",    1f,   200f,   p.BulletRadiusMm,  PushAmmo);
            _gravity   = new ParameterControl(_hud, "gravity",   1f,   25f,    p.Gravity,         PushParameters);
            _timeScale = new ParameterControl(_hud, "timescale", 0.1f, 3f,     p.TimeScale,       PushParameters);

            _rows        = new ParameterControl(_hud, "rows",    1f,   20f,  wall.Rows,     ScheduleWall, "0");
            _cols        = new ParameterControl(_hud, "cols",    1f,   20f,  wall.Columns,  ScheduleWall, "0");
            _depth       = new ParameterControl(_hud, "depth",   1f,   10f,  wall.Depth,    ScheduleWall, "0");
            _boxSize     = new ParameterControl(_hud, "boxsize", 0.1f, 3f,   wall.BoxSize,  ScheduleWall);
            _boxMass     = new ParameterControl(_hud, "boxmass", 0.1f, 50f,  wall.BoxMass,  ScheduleWall);
            _boxDistance = new ParameterControl(_hud, "boxdist", 5f,   150f, wall.Distance, ScheduleWall, "0.#");

            _preset = _hud.Q<DropdownField>("preset-dropdown");
            _preset.choices = _presets.Select(b => b.PresetName).Append(CustomPreset).ToList();
            _preset.RegisterValueChangedCallback(_ =>
            {
                if (_preset.index < _presets.Length) SelectPreset(_preset.index);
            });
        }

        private void SelectPreset(int index)
        {
            BulletPreset preset = _presets[index];
            _preset.SetValueWithoutNotify(preset.PresetName);
            _velocity.Value = preset.MuzzleVelocity;
            _mass.Value     = preset.MassGrams;
            _radius.Value   = preset.RadiusMm;
            PushParameters();
        }

        private void PushAmmo()
        {
            _preset.SetValueWithoutNotify(CustomPreset);
            PushParameters();
        }

        // Al girar el cañón se mueve la boca, y la distancia a la pared se mide desde ahí.
        private void PushAngle()
        {
            PushParameters();
            ScheduleWall();
        }

        private void PushParameters()
        {
            RearmIfFinished();
            _sim.SetVelocity(_velocity.Value);
            _sim.SetMass(_mass.Value);
            _sim.SetRadius(_radius.Value);
            _sim.SetGravity(_gravity.Value);
            _sim.SetTimeScale(_timeScale.Value);
            _sim.SetPresetName(_preset.value);
            _sim.SetAngle(_angle.Value);
            RefreshForecast();

            float kilos = _mass.Value / 1000f;
            _hud.Q<Label>("sum-ammo").text = kilos >= 1f
                ? Numbers.Of(kilos, "0.#") + " kg"
                : Numbers.Of(_mass.Value, "0.#") + " g";
            _hud.Q<Label>("sum-world").text =
                $"{Numbers.Of(_gravity.Value, "0.##")} m/s² · {Numbers.Of(_timeScale.Value, "0.##")}×";
        }

        /// <summary>Lleva a los controles los valores del modelo.</summary>
        private void ReadParameters()
        {
            BallisticParameters p = _sim.Params;
            string preset    = _preset.choices.Contains(p.PresetName) ? p.PresetName : CustomPreset;
            _angle.Value     = p.AngleDegrees;
            _velocity.Value  = p.InitialVelocity;
            _mass.Value      = p.BulletMassG;
            _radius.Value    = p.BulletRadiusMm;
            _gravity.Value   = p.Gravity;
            _timeScale.Value = p.TimeScale;
            _preset.SetValueWithoutNotify(preset);
            PushAngle();
        }

        // Mover un deslizador avisa en cada píxel: esperar un instante evita rearmar la pared cada vez.
        private void ScheduleWall()
        {
            _wallRebuild ??= _hud.schedule.Execute(ApplyWall);
            _wallRebuild.ExecuteLater(WallRebuildMs);
        }

        private void ApplyWall()
        {
            RearmIfFinished();
            if (!_state.IsSetup) return; // se disparó antes de que venciera la espera

            var config = new TargetGridConfig
            {
                Rows     = _rows.IntValue,
                Columns  = _cols.IntValue,
                Depth    = _depth.IntValue,
                BoxSize  = _boxSize.Value,
                BoxMass  = _boxMass.Value,
                Distance = _boxDistance.Value,
            };

            if (_targetSpawner.ApplyConfig(config))
            {
                _rows.Value  = config.Rows;
                _cols.Value  = config.Columns;
                _depth.Value = config.Depth;
                ShowToast($"La pared se ajustó al máximo de {TargetGridConfig.MaxBoxes} cajas");
            }

            _hud.Q<Label>("sum-wall").text =
                $"{config.Rows}×{config.Columns}×{config.Depth} a {Numbers.Of(config.Distance, "0.#")} m";
            RefreshForecast();
        }

        private void RefreshForecast()
        {
            if (_state.IsSetup) _report.ShowForecast(_sim.Params, _sim.MuzzleHeight, _targetSpawner.Config);
        }

        /// <summary>Tocar un parámetro después de un tiro vuelve a preparar la escena.</summary>
        private void RearmIfFinished()
        {
            if (_state.IsFinished) _sim.Reset();
        }

        // ── Acciones y estado ─────────────────────────────────────────────────────

        private void BindActions()
        {
            _fireButton  = _hud.Q<Button>("btn-fire");
            _pauseButton = _hud.Q<Button>("btn-pause");
            _stepButton  = _hud.Q<Button>("btn-step");
            _resetButton = _hud.Q<Button>("btn-reset");
            _toast       = _hud.Q<Label>("toast");

            _fireButton.clicked  += _sim.Fire;
            _pauseButton.clicked += _sim.TogglePause;
            _stepButton.clicked  += _sim.StepFrame;
            _resetButton.clicked += _sim.Reset;

            _hud.Q<Button>("btn-flight-reset").clicked += _sim.Reset;
            _hud.Q<Button>("btn-export").clicked       += Export;
            _hud.Q<Button>("btn-history").clicked      += _history.Open;
            _hud.Q<Button>("btn-challenges").clicked   += _challengeWindow.Open;
        }

        private void Export()
        {
            string file = _sim.ExportSession();
            ShowToast(file == null ? "Todavía no hay disparos para exportar" : $"CSV exportado: {file}");
        }

        private void ShowState(GameStateManager.SimState state)
        {
            foreach (GameStateManager.SimState s in Enum.GetValues(typeof(GameStateManager.SimState)))
                _hud.EnableInClassList($"state-{s.ToString().ToLowerInvariant()}", s == state);

            bool paused = state == GameStateManager.SimState.Paused;
            bool ready  = state == GameStateManager.SimState.Setup || state == GameStateManager.SimState.Finished;

            _hud.Query(className: "locks-in-batch").ForEach(e => e.SetEnabled(ready));
            _resetButton.SetEnabled(state != GameStateManager.SimState.Setup);
            _resetButton.text = state == GameStateManager.SimState.BatchRunning ? "Detener lote" : "Reiniciar";
            _stepButton.SetEnabled(paused);
            _pauseButton.text = paused ? "Reanudar" : "Pausar";

            if (state == GameStateManager.SimState.Firing && _sim.Bullet.IsFlying && _sim.Bullet.ElapsedTime <= 0f)
                _status.text = "";

            RefreshForecast();
            ScheduleViewport(ready);
        }

        private void HandleShotCompleted(ShotData shot) => _report.ShowShot(shot, _sim.LastPath);

        private void HandleBoxCount(int count) =>
            _status.text = count == 1 ? "1 caja golpeada" : $"{count} cajas golpeadas";

        private void HandleChallengeCompleted(Challenge challenge)
        {
            _challengeWindow.Refresh();
            _effects.PlaySuccess();
            ShowToast($"Desafío cumplido: {challenge.Title}");
        }

        private void ShowToast(string message)
        {
            _toast.text = message;
            _toast.AddToClassList(OpenClass);
            _toastHide ??= _hud.schedule.Execute(() => _toast.RemoveFromClassList(OpenClass));
            _toastHide.ExecuteLater(ToastMs);
        }

        // ── Lugar de la escena ────────────────────────────────────────────────────

        // Al entrar los paneles, la escena se achica recién cuando terminaron de taparla.
        private void ScheduleViewport(bool panelsEntering)
        {
            _viewportUpdate ??= _hud.schedule.Execute(UpdateViewport);
            _viewportUpdate.ExecuteLater(panelsEntering ? PanelsSlideMs : 0);
        }

        private void UpdateViewport()
        {
            float width = _hud.resolvedStyle.width, height = _hud.resolvedStyle.height;
            if (!(width > 0f) || !(height > 0f)) return;

            bool  flying = _state.IsFiring || _state.IsPaused;
            float left   = flying ? 0f : _column.resolvedStyle.width / width;
            float bottom = flying ? 0f : _strip.resolvedStyle.height / height;
            CameraInput.Viewport = new Rect(left, bottom, 1f - left, 1f - bottom);
        }

        // ── Vuelo ─────────────────────────────────────────────────────────────────

        private void BindFlight()
        {
            _status         = _hud.Q<Label>("lbl-status");
            _flightTime     = _hud.Q<Label>("flight-time");
            _flightDistance = _hud.Q<Label>("flight-distance");
            _flightHeight   = _hud.Q<Label>("flight-height");
            _flightSpeed    = _hud.Q<Label>("flight-speed");

            var image = _hud.Q<UnityEngine.UIElements.Image>("pip-image");
            image.image     = _pipCamera.RenderTexture;
            image.scaleMode = ScaleMode.ScaleAndCrop;
        }

        private void UpdateFlight()
        {
            BulletController bullet = _sim.Bullet;
            if (!bullet.IsFlying) return; // tras el impacto quedan los últimos valores

            BallisticParameters p = _sim.Params;
            Vector3 position = bullet.transform.position;
            _flightTime.text     = Numbers.Of(bullet.ElapsedTime, "0.00") + " s";
            _flightDistance.text = Numbers.Of(position.x - bullet.Origin.x) + " m";
            _flightHeight.text   = Numbers.Of(position.y) + " m";
            _flightSpeed.text    = Numbers.Of(BulletPhysics.Speed(
                p.AngleDegrees, p.InitialVelocity, p.Gravity, bullet.ElapsedTime)) + " m/s";
        }

        // ── Secciones y opciones ──────────────────────────────────────────────────

        /// <summary>Une cada encabezado "tab-x" con su cuerpo "panel-x". Se abre uno por vez, o ninguno.</summary>
        private void BindSections()
        {
            _hud.Query<Button>(className: "section-header").ForEach(header =>
            {
                VisualElement body = _hud.Q("panel-" + header.name.Substring("tab-".Length));
                _sections.Add((header, body));
                header.clicked += () => OpenSection(header.parent.ClassListContains(OpenClass) ? null : header);
            });
            OpenSection(_sections[0].header);
        }

        private void OpenSection(Button open)
        {
            foreach (var (header, body) in _sections)
            {
                header.parent.EnableInClassList(OpenClass, header == open);
                body.style.display = header == open ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void BindOptions()
        {
            var slowMotion = _hud.Q<Toggle>("toggle-slowmo");
            slowMotion.SetValueWithoutNotify(_sim.SlowMotionOnImpact);
            slowMotion.RegisterValueChangedCallback(e => _sim.SlowMotionOnImpact = e.newValue);

            var sound = _hud.Q<Toggle>("toggle-sound");
            sound.SetValueWithoutNotify(!ShotEffects.Muted);
            sound.RegisterValueChangedCallback(e => ShotEffects.Muted = !e.newValue);
        }
    }
}
