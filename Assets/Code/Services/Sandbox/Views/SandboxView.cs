using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Sandbox.Services;
using BH.Services.Shared;
using BH.Services.Shared.Arena;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Tutorial;
using BH.Services.Shared.UI;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Sandbox.Views
{
    // ONE VIEW FOR THE WHOLE PANEL, five pages inside it. The pages are sections of one surface rather
    // than screens of their own - none of them is ever shown without the others one tap away - so
    // they are plain elements this view toggles, not Views in the ViewManager's stack.
    //
    // THE PANEL IS A WIDTH, exactly like the editor's side panels, and it uses the same pieces
    // (Services.Shared's PanelSwipeHandle and PanelSwipeState, Docs/Editor/PANELS.md): a click on the
    // handle toggles it animated, a swipe drags it. It opens on the Tutorial page while the tutorial
    // runs and on the home page otherwise, at its narrowest open width.
    //
    // WHILE THE TUTORIAL RUNS THE PANEL FOLDS AWAY and the step shows as a small card at the top of
    // the screen instead. Even at its narrowest the panel takes 38% of a phone held sideways - exactly
    // where a second finger lands to dash - and a tutorial cannot ask for a dash while covering the
    // place to do it. The card passes every touch through (see the UXML). The panel opens again by
    // itself for the steps that are answered ON it (StepNeedsPanel), and the handle still opens it
    // at any time; a second finger dashes over it all the same (ControlService's second-finger
    // guard).
    //
    // THE PAUSE IS THE RUN'S PAUSE (SandboxArenaService.SetPaused) with the game's window over it, and
    // Back opens it rather than leaving - leaving is the window's own button, or the panel's Exit.
    //
    // A CONTROL MODE IS WRITTEN FOR THE DEVICE STEERING RIGHT NOW (ControlService.ActiveDevice) - the
    // one whose mode the player is feeling. Nothing else changes, and every write is saved the way the
    // settings screen saves one.

    /// <summary> The sandbox's screen: the arena behind, the folding side panel in front. </summary>
    public class SandboxView : ViewParent, ITickable
    {
        private const string StepKeyPrefix = "sandbox_tutorial_";
        private const string ExitKey = "Menu";
        private const string GameKey = "Game";

        // The builtin tutorial level's id, the one Assets/StreamingAssets/levels/tutorial carries and
        // BuiltinLevelsSettingsScriptable keeps across bakes.
        private static readonly LevelId TutorialLevelId = new("cf371660-1266-4ef6-978b-b45465e036c1");

        // Wide enough that the attack grid's two columns and a slider with its readout and its "?" fit
        // on a phone held sideways; the old 28% cut them. It OPENS at that narrowest width, leaving
        // the arena as much room as it can.
        private static readonly PanelRange PanelWidth = new(38f, 38f, 70f);

        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;
        private readonly FileLoaderService _fileLoader;
        private readonly LevelsExplorer _levelsExplorer;
        private readonly LevelsCache _levelsCache;
        private readonly ControlService _controls;
        private readonly SandboxArenaService _arena;
        private readonly SandboxAvatarService _avatar;
        private readonly SandboxTutorialService _tutorial;
        private readonly SandboxCameraService _camera;
        private readonly Camera _unityCamera;
        private readonly OnScreenControlsView _onScreenControls;

        private readonly VisualElement _panel;
        private readonly Button _handle;
        private readonly Dictionary<Button, VisualElement> _pages = new();
        private readonly Button _tabHome;
        private readonly Button _tabTutorial;
        private readonly Button _tabAttacks;

        private readonly Label _stepTitle;
        private readonly Label _stepBody;
        private readonly VisualElement _stepBarFill;
        private readonly VisualElement _card;
        private readonly Label _cardTitle;
        private readonly Label _cardBody;
        private readonly VisualElement _cardBarFill;
        private readonly VisualElement _stepList;
        private readonly Button _confirmMode;
        private readonly Button _playLevel;
        private readonly Button _restart;

        private readonly Label _device;
        private readonly Button[] _modes;
        private readonly VisualElement _tutorialModeRow;
        private readonly Button[] _tutorialModes;
        private readonly Toggle _gyro;
        private readonly Button _controlSettings;

        private readonly Toggle _auto;
        private readonly Slider _gap;
        private readonly Label _gapValue;
        private readonly Button _clear;
        private readonly (Button button, ArenaAttackKind kind)[] _attackButtons;

        private readonly (Button button, int lives)[] _lives;
        private readonly Slider _speed;
        private readonly Label _speedValue;
        private readonly Toggle _bot;
        private readonly Toggle _freeCamera;
        private readonly Button _cameraBack;
        private readonly VisualElement _cameraFrame;

        private readonly Button _settings;
        private readonly Button _exit;

        private readonly Button _pause;
        private readonly VisualElement _pauseView;
        private readonly VisualElement _pauseOverlay;
        private readonly Button _pauseClose;
        private readonly Button _pauseContinue;
        private readonly Button _pauseSettings;
        private readonly Button _pauseMenu;
        private IDisposable _pauseBackdrop;

        private readonly CompositeDisposable _disposables = new();
        private readonly CancellationTokenSource _cancellation = new();
        private PanelSwipeHandle _gesture;
        private PanelSwipeState _state;
        private IDisposable _cancelSubscription;
        private ControlDevice? _shownDevice;

        public SandboxView(GameData gameData, ILocalizedText text, KeybindingsService keybindings,
            ScopeManager scopeManager, FileLoaderService fileLoader, LevelsExplorer levelsExplorer,
            LevelsCache levelsCache, ControlService controls, SandboxArenaService arena,
            SandboxAvatarService avatar, SandboxTutorialService tutorial, OnScreenControlsView onScreenControls,
            SandboxCameraService camera, Camera unityCamera, VisualElement root) : base(root)
        {
            _camera = camera;
            _unityCamera = unityCamera;
            _gameData = gameData;
            _text = text;
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            _fileLoader = fileLoader;
            _levelsExplorer = levelsExplorer;
            _levelsCache = levelsCache;
            _controls = controls;
            _arena = arena;
            _avatar = avatar;
            _tutorial = tutorial;
            _onScreenControls = onScreenControls;

            _panel = Root.Q("sandbox-panel");
            _handle = Root.Q<Button>("sandbox-panel-handle");

            _tabHome = Root.Q<Button>("sandbox-tab-home");
            _tabTutorial = Root.Q<Button>("sandbox-tab-tutorial");
            _tabAttacks = Root.Q<Button>("sandbox-tab-attacks");
            _pages[_tabHome] = Root.Q("sandbox-page-home");
            _pages[_tabTutorial] = Root.Q("sandbox-page-tutorial");
            _pages[Root.Q<Button>("sandbox-tab-controls")] = Root.Q("sandbox-page-controls");
            _pages[_tabAttacks] = Root.Q("sandbox-page-attacks");
            _pages[Root.Q<Button>("sandbox-tab-game")] = Root.Q("sandbox-page-game");

            _stepTitle = Root.Q<Label>("sandbox-tutorial-title");
            _stepBody = Root.Q<Label>("sandbox-tutorial-body");
            _stepBarFill = Root.Q("sandbox-tutorial-bar-fill");
            _card = Root.Q("sandbox-tutorial-card");
            _cardTitle = Root.Q<Label>("sandbox-tutorial-card-title");
            _cardBody = Root.Q<Label>("sandbox-tutorial-card-body");
            _cardBarFill = Root.Q("sandbox-tutorial-card-bar-fill");
            _stepList = Root.Q("sandbox-tutorial-steps");
            _confirmMode = Root.Q<Button>("sandbox-tutorial-confirm-mode");
            _playLevel = Root.Q<Button>("sandbox-tutorial-play-level");
            _restart = Root.Q<Button>("sandbox-tutorial-restart");

            _device = Root.Q<Label>("sandbox-controls-device");
            _modes = new[]
            {
                Root.Q<Button>("sandbox-mode-absolute"),
                Root.Q<Button>("sandbox-mode-relative"),
                Root.Q<Button>("sandbox-mode-direction"),
            };
            _tutorialModeRow = Root.Q("sandbox-tutorial-modes");
            _tutorialModes = new[]
            {
                Root.Q<Button>("sandbox-tutorial-mode-absolute"),
                Root.Q<Button>("sandbox-tutorial-mode-relative"),
                Root.Q<Button>("sandbox-tutorial-mode-direction"),
            };
            _gyro = Root.Q<Toggle>("sandbox-controls-gyro");
            _controlSettings = Root.Q<Button>("sandbox-controls-settings");

            _auto = Root.Q<Toggle>("sandbox-attacks-auto");
            _gap = Root.Q<Slider>("sandbox-attacks-gap");
            _gapValue = Root.Q<Label>("sandbox-attacks-gap-value");
            _clear = Root.Q<Button>("sandbox-attacks-clear");
            _attackButtons = new[]
            {
                (Root.Q<Button>("sandbox-attack-volley"), ArenaAttackKind.Volley),
                (Root.Q<Button>("sandbox-attack-rain"), ArenaAttackKind.Rain),
                (Root.Q<Button>("sandbox-attack-aimed"), ArenaAttackKind.Aimed),
                (Root.Q<Button>("sandbox-attack-bloom"), ArenaAttackKind.Bloom),
                (Root.Q<Button>("sandbox-attack-sweep"), ArenaAttackKind.Sweep),
                (Root.Q<Button>("sandbox-attack-closing-ring"), ArenaAttackKind.ClosingRing),
            };

            _lives = new[]
            {
                (Root.Q<Button>("sandbox-lives-0"), 0),
                (Root.Q<Button>("sandbox-lives-1"), 1),
                (Root.Q<Button>("sandbox-lives-3"), 3),
                (Root.Q<Button>("sandbox-lives-5"), 5),
            };
            _speed = Root.Q<Slider>("sandbox-game-speed");
            _speedValue = Root.Q<Label>("sandbox-game-speed-value");
            _bot = Root.Q<Toggle>("sandbox-game-bot");
            _freeCamera = Root.Q<Toggle>("sandbox-game-free-camera");
            _cameraBack = Root.Q<Button>("sandbox-camera-back");
            _cameraFrame = Root.Q("sandbox-camera-frame");

            _settings = Root.Q<Button>("sandbox-settings");
            _exit = Root.Q<Button>("sandbox-exit");

            _pause = Root.Q<Button>("sandbox-pause");
            _pauseView = Root.Q("sandbox-pause-view");
            _pauseOverlay = Root.Q("sandbox-pause-overlay");
            _pauseClose = Root.Q<Button>("sandbox-pause-close");
            _pauseContinue = Root.Q<Button>("sandbox-pause-continue");
            _pauseSettings = Root.Q<Button>("sandbox-pause-settings");
            _pauseMenu = Root.Q<Button>("sandbox-pause-menu");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            AddChild(_onScreenControls);

            // The handle's own Clickable is removed - PanelSwipeHandle owns the pointer outright, see
            // its header for the capture fight a second owner starts.
            _handle.clickable = null;
            _gesture = new PanelSwipeHandle(_handle, true,
                onClick: () => SetPanelOpen(!_state.IsOpen, animated: true),
                onPress: () => _state.Press(),
                onDrag: travel => _state.Drag(travel, Root.resolvedStyle.width, PanelEdge.Left, PanelWidth),
                onRelease: () => _state.Release(PanelWidth));

            foreach (var tab in _pages.Keys)
            {
                var captured = tab;
                captured.clicked += () => SelectPage(captured);
            }

            _confirmMode.clicked += _tutorial.ConfirmMode;
            _restart.clicked += StartTutorial;
            _camera.SetSurface(ControlPointerGuard.FindSurface(Root));
            _playLevel.clicked += () => PlayTutorialLevelAsync().Forget();

            // The Choose-mode step carries its own copy of the three mode buttons, so the player picks
            // right where the step is asking rather than being sent to another tab.
            for (var i = 0; i < _modes.Length; i++)
            {
                var mode = (ControlMode)i;
                _modes[i].clicked += () => SetMode(mode);
                _tutorialModes[i].clicked += () => SetMode(mode);
            }

            _gyro.RegisterValueChangedCallback(evt => SetGyro(evt.newValue));
            _controlSettings.clicked += () => Manager.Show<SettingsView>().SelectTab(SettingsTab.Controls);

            foreach (var (button, kind) in _attackButtons)
            {
                var captured = kind;
                button.clicked += () => _arena.Fire(captured);
            }

            _auto.RegisterValueChangedCallback(evt => _arena.Auto = evt.newValue);
            _gap.RegisterValueChangedCallback(evt =>
            {
                _arena.SetWaveGap(evt.newValue);
                _gapValue.text = FormatValue(evt.newValue);
            });
            _clear.clicked += _arena.Clear;

            foreach (var (button, lives) in _lives)
            {
                var captured = lives;
                button.clicked += () =>
                {
                    _arena.SetLives(captured);
                    RefreshLives();
                };
            }

            _speed.RegisterValueChangedCallback(evt =>
            {
                _arena.TimeScale = evt.newValue;
                _speedValue.text = FormatValue(evt.newValue);
            });
            _bot.RegisterValueChangedCallback(evt => _avatar.BotPlays = evt.newValue);
            _freeCamera.RegisterValueChangedCallback(evt =>
            {
                _camera.SetFree(evt.newValue);
                RefreshCamera();
            });
            _cameraBack.clicked += _camera.Recenter;

            _settings.clicked += () => Manager.Show<SettingsView>();
            _exit.clicked += Exit;

            _pause.clicked += () => SetPaused(true);
            _pauseClose.clicked += () => SetPaused(false);
            _pauseContinue.clicked += () => SetPaused(false);
            _pauseSettings.clicked += () => Manager.Show<SettingsView>();
            _pauseMenu.clicked += Exit;
            _pauseBackdrop = _pauseOverlay.SubscribeBackdropClose(() => SetPaused(false));

            _tutorial.StepChanged.Subscribe(step =>
            {
                RefreshTutorial();
                FoldForTutorial(step, animated: true);
            }).AddTo(_disposables);
            _tutorial.StepFailed.Subscribe(_ => RefreshTutorial()).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ =>
            {
                _shownDevice = null;
                RefreshTutorial();
                RefreshControls();
            }).AddTo(_disposables);
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            _gap.SetValueWithoutNotify(_arena.WaveGapSeconds);
            _gapValue.text = FormatValue(_arena.WaveGapSeconds);
            _speed.SetValueWithoutNotify(_arena.TimeScale);
            _speedValue.text = FormatValue(_arena.TimeScale);
            _auto.SetValueWithoutNotify(_arena.Auto);
            _bot.SetValueWithoutNotify(_avatar.BotPlays);
            _freeCamera.SetValueWithoutNotify(_camera.Free);
            RefreshCamera();

            SelectPage(_tutorial.Running ? _tabTutorial : _tabHome);
            SetPanelOpen(true, animated: false);
            if (_tutorial.Running) FoldForTutorial(_tutorial.Step, animated: false);
            RefreshTutorial();
            RefreshControls();
            RefreshLives();

            SetPaused(_arena.Paused);
            _cancelSubscription = _keybindings.SubscribeCancelWindow(OnCancel);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelSubscription?.Dispose();
            _cancelSubscription = null;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelSubscription?.Dispose();
            _pauseBackdrop?.Dispose();
            _gesture?.Dispose();
            _cancellation.Cancel();
            _cancellation.Dispose();
            _disposables.Dispose();
        }

        public void Tick()
        {
            if (!IsVisible) return;

            _state.Step(Time.unscaledDeltaTime);
            ApplyPanelWidth();

            if (_tutorial.Running)
            {
                var fill = Length.Percent(_tutorial.StepFraction * 100f);
                _stepBarFill.style.width = fill;
                _cardBarFill.style.width = fill;
            }

            RefreshCard();

            // The steering device changes the moment the player picks up another one, and the
            // Controls page answers for THAT device, so it follows it.
            if (_controls.ActiveDevice() != _shownDevice) RefreshControls();

            if (_camera.Free) PlaceCameraFrame();
        }

        private void StartTutorial()
        {
            _tutorial.Begin();
            SelectPage(_tabTutorial);
            FoldForTutorial(_tutorial.Step, animated: true);
        }

        private void SelectStep(TutorialStep step)
        {
            _tutorial.Select(step);
            SelectPage(_tabTutorial);
            FoldForTutorial(_tutorial.Step, animated: true);
        }

        /// <summary> Closes the panel for a step played in the arena, opens it on the Tutorial page for
        /// one answered on the panel - reaching the end included, so the tutorial level's button is in
        /// front of the player the moment the last step passes. Asked on a step change only, so a
        /// player who opened the panel by hand keeps it open until the next step. </summary>
        private void FoldForTutorial(TutorialStep step, bool animated)
        {
            if (!_tutorial.Running && step != TutorialStep.Done) return;

            var open = StepNeedsPanel(step);
            if (open) SelectPage(_tabTutorial);
            SetPanelOpen(open, animated);
            RefreshCard();
        }

        /// <summary> Choosing a mode is done with the panel's buttons, and the finished step offers
        /// the tutorial level there. </summary>
        private static bool StepNeedsPanel(TutorialStep step)
            => step is TutorialStep.ChooseMode or TutorialStep.Done;

        private void RefreshCard()
        {
            var show = _tutorial.Running && !StepNeedsPanel(_tutorial.Step) && _state.Percent <= 0f;
            _card.EnableInClassList("sandbox-tutorial-card--open", show);
        }

        #region Pause

        // Back from a pad does not OPEN the window, as in a run (GameView.OnCancel): East is a button a
        // thumb rests near while steering. It does close it.
        private void OnCancel()
        {
            if (_arena.Paused) SetPaused(false);
            else if (!_keybindings.CancelFromGamepad) SetPaused(true);
        }

        private void SetPaused(bool paused)
        {
            _arena.SetPaused(paused);
            _pauseView.EnableInClassList("sandbox-pause-view--open", paused);
        }

        #endregion

        #region Camera

        private void RefreshCamera()
        {
            var free = _camera.Free;
            _cameraBack.style.display = free ? DisplayStyle.Flex : DisplayStyle.None;
            _cameraFrame.style.display = free ? DisplayStyle.Flex : DisplayStyle.None;
            if (free) PlaceCameraFrame();
        }

        // The level camera's rect, projected through the free Unity camera onto this screen. Screen
        // pixels have their origin at the bottom left and the panel at the top left, so y flips; the
        // panel's own layout size is what the elements were laid out in.
        private void PlaceCameraFrame()
        {
            var size = Root.layout.size;
            if (Screen.width <= 0 || Screen.height <= 0 || size.x <= 0f || size.y <= 0f) return;

            var level = CameraMath.DefaultCameraTransform;
            var half = level.size * 0.5f;
            var min = _unityCamera.WorldToScreenPoint(new Vector3(level.position.x - half.x, level.position.y - half.y, 0f));
            var max = _unityCamera.WorldToScreenPoint(new Vector3(level.position.x + half.x, level.position.y + half.y, 0f));

            var left = min.x / Screen.width * size.x;
            var right = max.x / Screen.width * size.x;
            var top = (1f - max.y / Screen.height) * size.y;
            var bottom = (1f - min.y / Screen.height) * size.y;

            _cameraFrame.style.left = left;
            _cameraFrame.style.top = top;
            _cameraFrame.style.width = Mathf.Max(0f, right - left);
            _cameraFrame.style.height = Mathf.Max(0f, bottom - top);
        }

        #endregion

        #region Panel

        private void SetPanelOpen(bool open, bool animated)
        {
            _state.SetOpen(open, PanelWidth, animated);
            ApplyPanelWidth();
        }

        private void ApplyPanelWidth()
        {
            var percent = _state.Percent;
            _panel.style.width = Length.Percent(percent);
            _panel.style.display = percent > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            _handle.style.left = Length.Percent(percent);
            _handle.EnableInClassList("sandbox-handle--inset", percent > 0f);
            _handle.style.rotate = new Rotate(Angle.Degrees(PanelSwipeMath.Rotation(percent, PanelWidth.Min)));
        }

        private void SelectPage(Button tab)
        {
            foreach (var (button, page) in _pages)
            {
                var open = button == tab;
                button.EnableInClassList("sandbox-selected", open);
                page.EnableInClassList("sandbox-page--open", open);
            }
        }

        #endregion

        #region Tutorial

        private void RefreshTutorial()
        {
            var running = _tutorial.Running;
            var step = _tutorial.Step;
            var done = step == TutorialStep.Done;

            if (!running && !done)
            {
                _stepTitle.text = _text.Get("sandbox_tutorial_idle_title");
                _stepBody.text = _text.Get("sandbox_tutorial_idle_body");
            }
            else
            {
                _stepTitle.text = _text.Get(StepKeyPrefix + StepSlug(step) + "_title");
                _stepBody.text = _text.Get(StepBodyKey(step));
            }

            _stepBarFill.style.width = Length.Percent(done ? 100f : 0f);
            _cardTitle.text = _stepTitle.text;
            _cardBody.text = _stepBody.text;
            _cardBarFill.style.width = _stepBarFill.style.width;
            var choosing = running && step == TutorialStep.ChooseMode;
            _confirmMode.style.display = choosing ? DisplayStyle.Flex : DisplayStyle.None;
            _tutorialModeRow.style.display = choosing ? DisplayStyle.Flex : DisplayStyle.None;
            _playLevel.style.display = done ? DisplayStyle.Flex : DisplayStyle.None;
            _restart.style.display = running ? DisplayStyle.None : DisplayStyle.Flex;

            // Rebuilt only when a step moves or fails - five chips, never per frame. A chip is a button:
            // pressing one plays that step, passed or not.
            _stepList.Clear();
            for (var s = TutorialStep.Move; s < TutorialStep.Done; s++)
            {
                var captured = s;
                var row = new Button(() => SelectStep(captured)) { text = _text.Get(StepKeyPrefix + StepSlug(s) + "_title") };
                row.AddToClassList("text1");
                row.AddToClassList("runtime-text");
                row.AddToClassList("sandbox-step");
                row.EnableInClassList("sandbox-step--done", _tutorial.IsPassed(s));
                row.EnableInClassList("sandbox-step--current", running && s == step);
                row.EnableInClassList("sandbox-step--failed", _tutorial.IsFailed(s));
                _stepList.Add(row);
            }

            if (choosing) RefreshControls();
        }

        private string StepBodyKey(TutorialStep step)
        {
            var key = StepKeyPrefix + StepSlug(step) + "_body";

            // Only the two steps that name a gesture say it per device; everything else is one text.
            if (step != TutorialStep.Move && step != TutorialStep.Dash) return key;

            return (_controls.ActiveDevice() ?? ControlDevice.Touchscreen) switch
            {
                ControlDevice.KeyboardMouse => key + "-mouse",
                ControlDevice.Gamepad => key + "-gamepad",
                ControlDevice.DeviceGyro => key + "-gyro",
                _ => key + "-touch",
            };
        }

        private static string StepSlug(TutorialStep step) => step switch
        {
            TutorialStep.Move => "move",
            TutorialStep.Dash => "dash",
            TutorialStep.Dodge => "dodge",
            TutorialStep.DashThrough => "dash-through",
            TutorialStep.ChooseMode => "choose-mode",
            _ => "done",
        };

        // The builtin tutorial level, played like any level launched from the menu: the explorer
        // fetches the sources, the cache holds the builtin copy, and Game takes it from GameData.
        private async UniTaskVoid PlayTutorialLevelAsync()
        {
            try
            {
                await _levelsExplorer.Fetch(_cancellation.Token);

                foreach (var info in _levelsCache.List)
                {
                    if (!info.IsValid() || !info.Meta.LevelId.Equals(TutorialLevelId)) continue;

                    _gameData.SetMeta(info);
                    _gameData.SetPlayerInfo(new LevelPlayerInfo(true, BotKind.None,
                        SandboxArenaService.DefaultLives, 1f, LevelRules.NullSeed, LaunchSource.Menu));
                    _scopeManager.Load(GameKey);
                    return;
                }

                BHLogger.LogError("The builtin tutorial level was not found among the level sources");
            }
            catch (OperationCanceledException)
            {
                // The sandbox closed while the sources were being read.
            }
        }

        #endregion

        #region Controls

        private void RefreshControls()
        {
            var device = _controls.ActiveDevice();
            _shownDevice = device;

            _device.text = device.HasValue ? _text.Get(EnumKeys.Key(device.Value)) : "-";

            var settings = _gameData.Settings.Controls;
            var current = device.HasValue ? settings.GetDevice(device.Value).GeneralMode : (ControlMode?)null;

            for (var i = 0; i < _modes.Length; i++)
            {
                var mode = (ControlMode)i;
                foreach (var button in new[] { _modes[i], _tutorialModes[i] })
                {
                    button.text = _text.Get(EnumKeys.Key(mode));
                    button.SetEnabled(device.HasValue && Supports(device.Value, mode));
                    button.EnableInClassList("sandbox-selected", current == mode);
                }
            }

            var gyroPresent = _controls.IsPresent(ControlDevice.DeviceGyro);
            _gyro.style.display = gyroPresent ? DisplayStyle.Flex : DisplayStyle.None;
            _gyro.SetValueWithoutNotify(settings.DeviceGyro.Active);
        }

        // The motion sensor has no Relative mode - its enum skips the value, so a cast would write a
        // member that does not exist.
        private static bool Supports(ControlDevice device, ControlMode mode) =>
            device != ControlDevice.DeviceGyro || mode != ControlMode.Relative;

        private void SetMode(ControlMode mode)
        {
            var device = _controls.ActiveDevice();
            if (!device.HasValue || !Supports(device.Value, mode)) return;

            var settings = _gameData.Settings.Controls;
            switch (device.Value)
            {
                case ControlDevice.KeyboardMouse:
                    settings.KeyboardMouse.Mode = (KeyboardMouseControlMode)mode;
                    break;
                case ControlDevice.Touchscreen:
                    settings.Touchscreen.Mode = (TouchscreenControlMode)mode;
                    break;
                case ControlDevice.Gamepad:
                    settings.Gamepad.Mode = (GamepadControlMode)mode;
                    break;
                case ControlDevice.DeviceGyro:
                    settings.DeviceGyro.Mode = (DeviceGyroControlMode)mode;
                    break;
            }

            RefreshControls();
            SaveSettingsAsync().Forget();
        }

        private void SetGyro(bool active)
        {
            _gameData.Settings.Controls.DeviceGyro.Active = active;
            RefreshControls();
            SaveSettingsAsync().Forget();
        }

        private async UniTaskVoid SaveSettingsAsync()
        {
            try
            {
                await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                    _gameData.Settings, token: _cancellation.Token);
                _gameData.SettingsChanged();
            }
            catch (OperationCanceledException)
            {
                // Closed inside the debounce; the change stays in memory and rides the next save.
            }
        }

        #endregion

        private void RefreshLives()
        {
            foreach (var (button, lives) in _lives)
                button.EnableInClassList("sandbox-selected", _arena.Lives == lives);
        }

        private void Exit() => _scopeManager.Load(ExitKey);

        // Two decimals, the readout the settings screen's sliders use.
        private static string FormatValue(float value) => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
}
