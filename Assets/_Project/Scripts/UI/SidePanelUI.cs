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
        private const string StripKey        = "strip-collapsed";
        private const long   WallRebuildMs   = 30;
        private const long   ReappearMs      = 280; // espera a que se deje de mover el control
        private const long   BulletCardMs    = 2600;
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
        private IVisualElementScheduledItem _wallRebuild, _wallReappear;

        // Tamaño del proyectil
        private VisualElement _bulletCard;
        private BulletViewer  _bulletViewer;
        private Label         _bulletSize, _bulletReference;
        private IVisualElementScheduledItem _bulletCardHide;

        private VisualElement _cameraHint;
        private UiIcon        _musicIcon, _soundIcon;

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
            _batch           = new BatchPanel(_hud, _sim, UseShot);
            _cloud           = new CloudPanel(_hud, _sim);
            _history         = new HistoryWindow(_hud);
            _challengeWindow = new ChallengeWindow(_hud);

            BindParameters();
            BindActions();
            BindSections();
            BindOptions();
            BindFlight();
            BindStrip();
            PrepareInput();

            _sim.OnShotCompleted      += HandleShotCompleted;
            _sim.OnBoxHitCountChanged += HandleBoxCount;
            _sim.OnBatchCompleted     += _batch.ShowResult;
            _cloud.Loaded             += ReadParameters;
            _challenges.OnCompleted   += HandleChallengeCompleted;
            _state.OnStateChanged.AddListener(ShowState);
            _hud.RegisterCallback<GeometryChangedEvent>(_ => UpdateViewport());

            ReadParameters();
            _batch.Refresh();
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
            // Un clic en la escena es para la cámara: suelta el campo que se estaba editando.
            if (CameraInput.LookPressedThisFrame) ReleaseKeyboard();
            CameraInput.TypingInUI = _root.focusController?.focusedElement != null;
            if (CameraInput.LookPressedThisFrame) _cameraHint.AddToClassList("is-gone");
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

            _root.pickingMode = PickingMode.Ignore;
            VisualElement panelRoot = _root.panel.visualTree;

            // Tocar cualquier cosa que no sea un campo de texto también lo suelta.
            panelRoot.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target is VisualElement target && target.GetFirstOfType<TextField>() == null) ReleaseKeyboard();
            }, TrickleDown.TrickleDown);

            // Unity usa WASD y las flechas para saltar entre campos: al mover la cámara enfocaba la velocidad
            // y las teclas se escribían ahí. Solo se conserva Tab.
            panelRoot.RegisterCallback<NavigationMoveEvent>(e =>
            {
                bool isTab = e.direction is NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous;
                if (isTab && _root.focusController.focusedElement != null) return;
                e.StopPropagation();
                _root.focusController.IgnoreEvent(e);
            }, TrickleDown.TrickleDown);

            _hud.Query<Button>().ForEach(b => b.clicked += _effects.PlayClick);
        }

        private void ReleaseKeyboard() => (_root.focusController?.focusedElement as VisualElement)?.Blur();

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
            else if (kb.mKey.wasPressedThisFrame)     ToggleMusic();
        }

        // ── Parámetros ────────────────────────────────────────────────────────────

        private void BindParameters()
        {
            BallisticParameters p    = _sim.Params;
            TargetGridConfig    wall = _targetSpawner.Config;

            _angle     = Control("angle",     0f,   90f,    p.AngleDegrees,    PushParameters, "0.#");
            _velocity  = Control("velocity",  10f,  500f,   p.InitialVelocity, PushAmmo,       "0.#");
            _mass      = Control("mass",      0.5f, 25000f, p.BulletMassG,     PushBullet,     "#,0.#");
            _radius    = Control("radius",    1f,   200f,   p.BulletRadiusMm,  PushBullet);
            _gravity   = Control("gravity",   1f,   25f,    p.Gravity,         PushParameters);
            _timeScale = Control("timescale", 0.1f, 3f,     p.TimeScale,       PushParameters);

            _rows        = Control("rows",    1f,   20f,  wall.Rows,     ScheduleWall, "0");
            _cols        = Control("cols",    1f,   20f,  wall.Columns,  ScheduleWall, "0");
            _depth       = Control("depth",   1f,   10f,  wall.Depth,    ScheduleWall, "0");
            _boxSize     = Control("boxsize", 0.1f, 3f,   wall.BoxSize,  ScheduleWall);
            _boxMass     = Control("boxmass", 0.1f, 50f,  wall.BoxMass,  ScheduleReappear);
            _boxDistance = Control("boxdist", 5f,   150f, wall.Distance, ScheduleReappear, "0.#");

            _bulletCard      = _hud.Q("bullet-card");
            _bulletViewer    = _hud.Q<BulletViewer>("bullet-viewer");
            _bulletSize      = _hud.Q<Label>("bullet-size");
            _bulletReference = _hud.Q<Label>("bullet-reference");

            _preset = _hud.Q<DropdownField>("preset-dropdown");
            _preset.choices = _presets.Select(b => b.PresetName).Append(CustomPreset).ToList();
            _preset.RegisterValueChangedCallback(_ =>
            {
                if (_preset.index < _presets.Length) SelectPreset(_preset.index);
            });
        }

        /// <summary>Crea un control que suena como una regla al moverse.</summary>
        private ParameterControl Control(string name, float min, float max, float value, Action onChanged, string format = "0.##") =>
            new ParameterControl(_hud, name, min, max, value, () => { _effects.PlayTick(); onChanged(); }, format);

        private void SelectPreset(int index)
        {
            BulletPreset preset = _presets[index];
            _preset.SetValueWithoutNotify(preset.PresetName);
            _velocity.Value = preset.MuzzleVelocity;
            _mass.Value     = preset.MassGrams;
            _radius.Value   = preset.RadiusMm;
            PushParameters();
            ShowBulletCard();
        }

        private void PushAmmo()
        {
            _preset.SetValueWithoutNotify(CustomPreset);
            PushParameters();
        }

        private void PushBullet()
        {
            PushAmmo();
            ShowBulletCard();
        }

        /// <summary>Muestra un momento el proyectil a escala, junto a algo conocido.</summary>
        private void ShowBulletCard()
        {
            float diameter = _radius.Value * 2f;
            _bulletReference.text = "junto a " + _bulletViewer.Show(_radius.Value);
            _bulletSize.text      = $"Ø {(diameter >= 100f ? Numbers.Of(diameter / 10f, "0.#") + " cm" : Numbers.Of(diameter, "0.#") + " mm")} · {FormatMass(_mass.Value)}";
            _bulletCard.AddToClassList(OpenClass);
            _bulletCardHide ??= _hud.schedule.Execute(() => _bulletCard.RemoveFromClassList(OpenClass));
            _bulletCardHide.ExecuteLater(BulletCardMs);
        }

        private static string FormatMass(float grams) =>
            grams >= 1000f ? Numbers.Of(grams / 1000f, "0.##") + " kg" : Numbers.Of(grams, "0.#") + " g";

        /// <summary>Lleva a los controles el ángulo y la velocidad de un tiro del lote.</summary>
        private void UseShot(float degrees, float metersPerSecond)
        {
            _angle.Value    = degrees;
            _velocity.Value = metersPerSecond;
            PushAmmo();
            ShowToast($"Listo para tirar a {Numbers.Of(degrees, "0.#")}° y {Numbers.Of(metersPerSecond, "0.#")} m/s");
        }

        private void PushParameters()
        {
            RearmIfFinished();
            _sim.SetShot(_angle.Value, _velocity.Value);
            _sim.SetMass(_mass.Value);
            _sim.SetRadius(_radius.Value);
            _sim.SetGravity(_gravity.Value);
            _sim.SetTimeScale(_timeScale.Value);
            _sim.SetPresetName(_preset.value);
            RefreshForecast();
            _batch.Refresh();

            _hud.Q<Label>("sum-ammo").text = $"{FormatMass(_mass.Value)} · {Numbers.Of(_radius.Value, "0.#")} mm";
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
            PushParameters();
        }

        // Mover un deslizador avisa en cada píxel: esperar un instante evita rearmar la pared cada vez.
        private void ScheduleWall()
        {
            _wallRebuild ??= _hud.schedule.Execute(ApplyWall);
            _wallRebuild.ExecuteLater(WallRebuildMs);
        }

        // La masa no se ve y la distancia se nota poco: la pared vuelve a aparecer para mostrar el cambio.
        private void ScheduleReappear()
        {
            ScheduleWall();
            _wallReappear ??= _hud.schedule.Execute(() => { if (_state.IsSetup) _targetSpawner.Reappear(); });
            _wallReappear.ExecuteLater(ReappearMs);
        }

        private void ApplyWall()
        {
            RearmIfFinished();
            if (!_state.IsSetup) return; // se disparó antes de que venciera la espera
            _report.ClearBatch(); // esos tiros eran contra otra pared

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
            if (_state.IsSetup) _report.ShowForecast(_sim.Params, _sim.Muzzle, _targetSpawner.Config);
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
            {
                _status.text = "";
                _report.ClearBatch();
            }
            if (state == GameStateManager.SimState.BatchRunning) _report.ClearBatch();

            RefreshForecast();
            _batch.Refresh();
            ScheduleViewport(ready);
        }

        private void HandleShotCompleted(ShotData shot)
        {
            if (!_sim.IsBatchRunning)
            {
                _report.ShowShot(shot, _sim.LastPath, _sim.CannonX);
                return;
            }
            _batch.Record(shot);
            _report.ShowBatchShot(shot, _sim.LastPath, _sim.CannonX, _batch.Hits, _batch.Fired);
        }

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
            _flightDistance.text = Numbers.Of(position.x - _sim.CannonX) + " m";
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

            _musicIcon = _hud.Q("btn-music").Q<UiIcon>();
            _soundIcon = _hud.Q("btn-sound").Q<UiIcon>();
            _musicIcon.Crossed = _effects.MusicMuted;
            _soundIcon.Crossed = _effects.SoundMuted;
            _hud.Q<Button>("btn-music").clicked += ToggleMusic;
            _hud.Q<Button>("btn-sound").clicked += () => _soundIcon.Crossed = _effects.SoundMuted = !_effects.SoundMuted;
        }

        private void ToggleMusic() => _musicIcon.Crossed = _effects.MusicMuted = !_effects.MusicMuted;

        // ── Franja inferior ───────────────────────────────────────────────────────

        private void BindStrip()
        {
            _cameraHint = _hud.Q("camera-hint");
            CollapseStrip(PlayerPrefs.GetInt(StripKey, 0) == 1);
            _hud.Q<Button>("btn-strip").clicked += () => CollapseStrip(!_strip.ClassListContains("is-collapsed"));
            _strip.RegisterCallback<GeometryChangedEvent>(_ => { if (!_state.IsFiring && !_state.IsPaused) UpdateViewport(); });
        }

        private void CollapseStrip(bool collapsed)
        {
            PlayerPrefs.SetInt(StripKey, collapsed ? 1 : 0);
            _strip.EnableInClassList("is-collapsed", collapsed);
            _hud.Q("btn-strip").Q<UiIcon>().style.rotate = new Rotate(collapsed ? 180f : 0f);
        }
    }
}
