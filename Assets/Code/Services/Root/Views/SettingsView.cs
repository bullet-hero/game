using BH.Services.Root.Services.ProfileTransfer;
using BH.Services.Shared.Keybindings;
using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services;
using BH.Services.Shared.Performance;
using BH.Services.Root.Utils;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Root.Views.Statistics;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Services.Shared.Build;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Elements;
using BH.Services.Shared.UI;
using BH.Services.Shared.Utils;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using UnityEngine;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using VContainer.Unity;

namespace BH.Services.Root.Views
{
    // Two shapes: flat tabs bind through SettingsValues, the Controls tab is adopted panel views. Everything
    // saves in one place (binders raise OnAnyChanged, this screen debounces). ITickable is for the Controls
    // "Active now" rows alone, guarded on IsVisible.

    public class SettingsView : ViewParent, ITickable
    {
        // The two resets on this screen that ask before they run - see ResetControls/Reset below for
        // why these two and not the other five.
        private const string ConfirmResetControlsKey = "settings_controls_confirm-reset";
        private const string ConfirmResetAllKey = "settings_other_confirm-reset";
        private const string QuickSetupButtonKey = "settings_general_quick-setup";

        // The confirmation is the label itself for a second and a bit, the way ErrorView answers a
        // copy - a screen whose whole job is fields has no other free surface, and a toast for one
        // click would be a second overlay to own.
        private const string VersionCopiedKey = "settings_common_version-copied";
        private const float VersionCopiedSeconds = 1.5f;

        private readonly KeybindingsService _keybindings;
        private readonly GameData _gameData;
        private readonly ILocalizedText _loc;
        private readonly FileLoaderService _fileLoader;
        private readonly ControlService _controls;
        private readonly OrientationService _orientation;
        private readonly DangerousActionView _dangerousAction;
        private readonly FullscreenToggleService _fullscreen;

        private readonly Button _back;
        private readonly Button _reset;
        private readonly Label _madeBy;
        private readonly Button _openFolder;
        private readonly Button _resetControls;

        // One reset per tab, that tab's own UserSettings group only. Controls (per PLATFORM) and Keybindings
        // (a rebind is not a field) keep their own handlers and, like the whole-screen reset in Other, are
        // red and confirmed.
        private readonly Button _resetGeneral;
        private readonly Button _resetAudio;
        private readonly Button _resetGraphics;
        private readonly Button _resetInterface;
        private readonly Button _resetGameEditor;

        // THE THREE VERSIONS ARE READ ONCE, not per show: none of them can change while the process
        // is running. What the Tick below drives is only the confirmation going away again.
        private readonly Label _version;
        private readonly Label _resolutionCurrent;
        private readonly Label _framerateCurrent;
        private readonly string _versionText;
        private float _versionCopiedUntil;

        private readonly SettingsValues _values;

        // Second faces over fields SettingsValues already binds: none writes the model, each sets its field,
        // whose ChangeEvent reaches the binder. A silent push is what they cannot hear, hence RefreshFaces
        // after every push.
        private static readonly string[] SegmentedDropdownNames =
        {
            "graphics-framerate-target", "graphics-vsync", "graphics-antialiasing-type",
            "graphics-antialiasing-msaa", "graphics-textures-compression", "graphics-textures-mipmaps",
            "graphics-textures-filtering", "graphics-textures-compression-quality",
            "graphics-effects-framerate-target", "interface-menu-background", "interface-levels-layout",
            "interface-screen-orientation", "game-editor-interface-levels-layout",
            "game-editor-timeline-time-format", "game-editor-interface-rotation-unit",
            "game-editor-interface-hierarchy-expansion", "game-editor-interface-timeline-expansion",
            "game-editor-level-serialize-mode", "game-editor-resources-serialize-mode",
            "game-editor-publish-language",
        };

        private readonly List<SegmentedDropdown> _segments = new();
        private readonly List<ValueChips> _chips = new();
        private readonly XYPad _statsAlignmentPad;

        // The toggle reads and writes the SERVICE, not UserSettings (the mode is not persisted). Leaving goes
        // through GameSavesFlow, which may refuse or ask, so the toggle is re-read after every answer.
        private readonly GameSavesService _saves;
        private readonly GameSavesFlow _savesFlow;
        private readonly Toggle _suppressSaves;
        private readonly VisualElement _savesSuppressedIcon;

        /// <summary> `.btn-icon1` is the shared icon-button ground; `.settings-mute` (SettingsStyle
        /// .uss) carries the glyph and the gap it sits in. </summary>
        private static readonly string[] MuteButtonClasses = { "btn-icon1", "settings-mute" };

        // Header actions: one authored group per tab, exactly one displayed (SettingsStyle.uss, "per-tab
        // actions"). Lockstep: this order = tab order in SettingsScreen.uxml = SettingsTab declaration order
        // (--settings <tab>).
        private static readonly string[] TabActionNames =
        {
            "tab-actions-general", "tab-actions-audio", "tab-actions-controls",
            "tab-actions-keybindings", "tab-actions-graphics", "tab-actions-interface",
            "tab-actions-game-editor", "tab-actions-profile", "tab-actions-other",
        };

        private readonly TabView _tabs;
        private readonly VisualElement[] _tabActions;

        // One per page with several sections (Graphics, Interface, Game Editor): state is per page because
        // the button is. General's one Advanced section needs none. See FoldoutCollapseGroup.
        private readonly FoldoutCollapseGroup _graphicsSections;
        private readonly FoldoutCollapseGroup _interfaceSections;
        private readonly FoldoutCollapseGroup _gameEditorSections;

        // Built here, not authored: they sit INSIDE the slider, in the gap no sibling can reach. See
        // SliderMuteButton.
        private readonly SliderMuteButton _audioVolumeMute;
        private readonly SliderMuteButton _audioGameMute;
        private readonly SliderMuteButton _audioUIMute;
        private readonly SliderMuteButton _audioEditorUIMute;
        private readonly SliderMuteButton _audioEditorGameMute;

        private readonly ControlsActiveView _controlsActive;
        private readonly ControlsCommonView _controlsCommon;
        private readonly ControlsDeviceView _controlsDevice;
        private readonly KeybindingsView _keybindingsView;
        private readonly ProfileView _profileView;
        private readonly CacheCleanupView _cacheCleanupView;
        private readonly ProfileTransferService _profileTransfer;

        private readonly AsyncRunner _anyChangedRunner;

        // QUICK SETUP OPENS FROM HERE, over this screen, and writes the same settings behind its back -
        // so its close is the one moment every field here may be stale, and the whole screen is
        // re-pushed then, exactly as a reset re-pushes it.
        private readonly QuickSetupView _quickSetup;
        private readonly Button _quickSetupButton;

        private readonly CompositeDisposable _disposables;
        private readonly DevicePerformanceSection _devicePerformance;

        public SettingsView(KeybindingsService keybindings, GameData gameData,
            FileLoaderService fileLoader, ControlService controls, OrientationService orientation,
            ControlsActiveView controlsActive, ControlsCommonView controlsCommon,
            ControlsDeviceView controlsDevice, KeybindingsView keybindingsView,
            ProfileView profileView, CacheCleanupView cacheCleanupView,
            ProfileTransferView profileTransferView, ProfileTransferService profileTransfer,
            CloudStatusView cloudStatusView,
            McpSettingsView mcpSettingsView, ILocalizedText loc,
            DangerousActionView dangerousAction, FullscreenToggleService fullscreen,
            BuildSpecService buildSpec, GameSavesService saves, GameSavesFlow savesFlow,
            LaunchArgsService launchArgs, QuickSetupView quickSetup, DeviceBenchmarkService benchmark,
            BenchmarkWindowView benchmarkWindow, DeviceProfileService deviceProfiles, LevelsCache levelsCache,
            LevelsExplorer levelsExplorer, VisualElement root) : base(root)
        {
            _devicePerformance = new DevicePerformanceSection(root, benchmark, benchmarkWindow, deviceProfiles,
                levelsCache, levelsExplorer, gameData, controls, loc);
            _quickSetup = quickSetup;
            _saves = saves;
            _savesFlow = savesFlow;
            _loc = loc;
            _dangerousAction = dangerousAction;
            _fullscreen = fullscreen;
            _keybindings = keybindings;
            _gameData = gameData;
            _fileLoader = fileLoader;
            _controls = controls;
            _orientation = orientation;

            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");

            // The one line on this screen that carries markup, and it has to: which WORD is the
            // link moves between languages, so the `<link>` sits inside the localized string
            // (SettingsStyle.uss' .settings-made-by says why). Rich text has no USS property.
            _madeBy = Root.Q<Label>("made-by");
            _madeBy.enableRichText = true;
            _openFolder = Root.Q<Button>("general-open-folder");
            _quickSetupButton = Root.Q<Button>("general-quick-setup");
            _resetControls = Root.Q<Button>("controls-reset");
            _resetGeneral = Root.Q<Button>("general-reset");
            _resetAudio = Root.Q<Button>("audio-reset");
            _resetGraphics = Root.Q<Button>("graphics-reset");
            _resetInterface = Root.Q<Button>("interface-reset");
            _resetGameEditor = Root.Q<Button>("game-editor-reset");

            _version = Root.Q<Label>("version");
            _resolutionCurrent = Root.Q<Label>("graphics-resolution-current");
            _framerateCurrent = Root.Q<Label>("graphics-framerate-current");
            _versionText = VersionText.Current(buildSpec.BuildType);

            _values = new SettingsValues(gameData, _loc, Root);
            _values.AutosaveOverride = launchArgs.Args.Autosave;

            foreach (var name in SegmentedDropdownNames)
            {
                var dropdown = Root.Q<DropdownField>(name);
                if (dropdown != null) _segments.Add(new SegmentedDropdown(dropdown));
            }

            _chips.Add(InsertChips(_values.Graphics_FixedFramerate, 30, 60, 90, 120, 144, 240));
            _chips.Add(InsertChips(_values.Graphics_Effects_FixedFramerate, 24, 30, 50, 60));
            _statsAlignmentPad = InsertPad(_values.Interface_StatsAlignmentY, 0f, 1f);

            _suppressSaves = Root.Q<Toggle>("suppress-game-saves");
            _savesSuppressedIcon = Root.Q<VisualElement>("saves-suppressed-icon");

            _audioVolumeMute = new SliderMuteButton(_values.Audio_Volume, MuteButtonClasses);
            _audioGameMute = new SliderMuteButton(_values.Audio_Game, MuteButtonClasses);
            _audioUIMute = new SliderMuteButton(_values.Audio_UI, MuteButtonClasses);
            _audioEditorUIMute = new SliderMuteButton(_values.Audio_EditorUI, MuteButtonClasses);
            _audioEditorGameMute = new SliderMuteButton(_values.Audio_EditorGame, MuteButtonClasses);

            _tabs = Root.Q<TabView>(className: "settings-tabs");
            _tabActions = new VisualElement[TabActionNames.Length];
            for (var i = 0; i < TabActionNames.Length; i++)
                _tabActions[i] = Root.Q<VisualElement>(TabActionNames[i]);

            _graphicsSections = BuildSectionGroup("graphics");
            _interfaceSections = BuildSectionGroup("interface");
            _gameEditorSections = BuildSectionGroup("game-editor");

            _controlsActive = controlsActive;
            _controlsCommon = controlsCommon;
            _controlsDevice = controlsDevice;
            _keybindingsView = keybindingsView;
            _profileView = profileView;
            _cacheCleanupView = cacheCleanupView;

            AddChild(controlsActive);
            AddChild(controlsCommon);
            AddChild(controlsDevice);
            AddChild(keybindingsView);
            AddChild(profileView);

            // The Other tab's storage rows. Adopted here for the reason every unmanaged view here is:
            // nothing else runs its InitializeImpl, and without it its four buttons are inert.
            AddChild(cacheCleanupView);
            AddChild(profileTransferView);
            AddChild(cloudStatusView);
            AddChild(mcpSettingsView);
            _profileTransfer = profileTransfer;

            _anyChangedRunner = new AsyncRunner(OnAnyChanged);

            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _back.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _reset.SubscribeCallback<ClickEvent>(Reset).AddTo(_disposables);
            _openFolder.SubscribeCallback<ClickEvent>(OpenFolder).AddTo(_disposables);

            // Ctrl+S while this screen is up writes settings.json now, whatever is still waiting out
            // its debounce included. Not offered in the editor's context, where it saves the level.
            _keybindings.On(ShortcutId.SettingsSave).Subscribe(_ =>
            {
                if (IsVisible) ForceSave();
            }).AddTo(_disposables);
            _quickSetupButton.SubscribeCallback<ClickEvent>(_ => Manager.Show<QuickSetupView>()).AddTo(_disposables);
            _quickSetup.Closed.Subscribe(_ =>
            {
                if (IsVisible) PushAll();
            }).AddTo(_disposables);

            // An imported profile replaced the settings this screen is showing.
            _profileTransfer.Imported.Subscribe(_ =>
            {
                if (IsVisible) PushAll();
            }).AddTo(_disposables);
            _resetControls.SubscribeCallback<ClickEvent>(ResetControls).AddTo(_disposables);
            _resetGeneral.SubscribeCallback<ClickEvent>(ResetGeneral).AddTo(_disposables);
            _resetAudio.SubscribeCallback<ClickEvent>(ResetAudio).AddTo(_disposables);
            _resetGraphics.SubscribeCallback<ClickEvent>(ResetGraphics).AddTo(_disposables);
            _resetInterface.SubscribeCallback<ClickEvent>(ResetInterface).AddTo(_disposables);
            _resetGameEditor.SubscribeCallback<ClickEvent>(ResetGameEditor).AddTo(_disposables);
            _version.SubscribeCallback<ClickEvent>(CopyVersion).AddTo(_disposables);
            _madeBy.SubscribeCallback<PointerUpLinkTagEvent>(OpenMadeByLink).AddTo(_disposables);
            _version.text = _versionText;

            _values.Push();
            _values.Register();
            _values.AddTo(_disposables);

            _suppressSaves.SubscribeCallbackValue<bool>(OnSuppressSavesChanged).AddTo(_disposables);
            _saves.SuppressedChanged.Subscribe(_ => PushSaves()).AddTo(_disposables);
            _loc.LanguageChanged.Subscribe(_ => PushSaves()).AddTo(_disposables);
            _loc.LanguageChanged.Subscribe(_ => PushQuickSetupButton()).AddTo(_disposables);
            PushQuickSetupButton();

            // Forgets the rate it last wrote, so the next Tick rewrites the readout in the new language.
            _loc.LanguageChanged.Subscribe(_ => _framerateShown = -1).AddTo(_disposables);
            PushSaves();

            // AFTER the push above, so each glyph starts on the value the settings file actually
            // holds; the buttons then follow the slider's own ChangeEvent and need nothing else.
            _audioVolumeMute.Register();
            _audioGameMute.Register();
            _audioUIMute.Register();
            _audioEditorUIMute.Register();
            _audioEditorGameMute.Register();
            _audioVolumeMute.AddTo(_disposables);
            _audioGameMute.AddTo(_disposables);
            _audioUIMute.AddTo(_disposables);
            _audioEditorUIMute.AddTo(_disposables);
            _audioEditorGameMute.AddTo(_disposables);

            if (_tabs != null)
            {
                _tabs.activeTabChanged += OnActiveTabChanged;
                Disposable.Create(() => _tabs.activeTabChanged -= OnActiveTabChanged).AddTo(_disposables);

                // Nine tabs in one strip, every caption localized, and the strip's own width fixed by
                // the screen around it - which is exactly the shape TabView answers the arrow question
                // wrongly for, once, and then never re-asks. See TabStripArrows.
                new TabStripArrows(_tabs).AddTo(_disposables);
            }

            // AFTER the fields are bound and before anything is pushed into them: registering only
            // reads what the UXML authors, and the first press is what writes.
            _graphicsSections.Register();
            _interfaceSections.Register();
            _gameEditorSections.Register();
            _graphicsSections.AddTo(_disposables);
            _interfaceSections.AddTo(_disposables);
            _gameEditorSections.AddTo(_disposables);

            PushTabActions();
            _values.OnAnyChanged.Subscribe(_ =>
            {
                _values.PushEnabled();
                PushFramerateEnabled();
                RefreshFaces();
                _anyChangedRunner.CallAsync();
            }).AddTo(_disposables);

            // AFTER SettingsValues' own language handler, which rebuilds the choices these read.
            _loc.LanguageChanged.Subscribe(_ => RefreshFaces()).AddTo(_disposables);

            // The pad writes through the two fields, so an overlay placed by dragging is saved by the
            // same callbacks a typed number is.
            _statsAlignmentPad?.Changed.Subscribe(point =>
            {
                _values.Interface_StatsAlignmentX.value = point.x;
                _values.Interface_StatsAlignmentY.value = point.y;
            }).AddTo(_disposables);

            foreach (var segment in _segments) segment.AddTo(_disposables);
            foreach (var chips in _chips) chips.AddTo(_disposables);

            _controlsActive.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _controlsCommon.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _controlsDevice.OnAnyChangedDeep.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _keybindingsView.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);

            _anyChangedRunner.AddTo(_disposables);

            _openFolder.SetEnabled(PathUtils.CanOpenFolder);

            // Two platform gates, opposite ways: Orientation is a phone setting (on desktop the row reports
            // the window's shape, PushOrientation); the three display rows are the mirror - a phone's window
            // is the screen.
            var honoursOrientation = OrientationMath.IsHonoured(_controls.Platform);
            var honoursWindow = DisplayModeUtils.HonoursWindowSettings(_controls.Platform);

            _values.Interface_ScreenOrientation.SetEnabled(honoursOrientation);
            _values.Graphics_WindowMode.SetEnabled(honoursWindow);
            _values.Graphics_Resolution.SetEnabled(honoursWindow);
            _values.Graphics_RenderScale.SetEnabled(honoursWindow);
            _values.Graphics_VSync.SetEnabled(honoursWindow);

            // On desktop the readout has to follow a window being dragged across the
            // breakpoint while the screen is open, which no settings event reports.
            if (!honoursOrientation)
                _orientation.PortraitChanged.Subscribe(_ => PushOrientation()).AddTo(_disposables);

            // F11 moves a setting without this screen, while it is on top (a Global shortcut): re-push the
            // one row (SettingsValues.PushWindowMode) or the dropdown names the mode it left.
            _fullscreen.Toggled.Subscribe(_ => _values.PushWindowMode()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _devicePerformance.Dispose();
        }

        private IDisposable _cancelDisposable;

        private int _resolutionShownWidth;
        private int _resolutionShownHeight;
        private int _framerateShown = -1;

        // The biggest closed subtree in the game and closed on EVERY screen (the menu: 2293 of 2329
        // elements). Detaching needs nothing on the scheduler and no geometry reads on show:
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();

            PushAll();
            _controlsDevice.ExpandOnly(ExpandedDevice());
            _devicePerformance.Refresh();

            // Tick only runs while this screen is visible, so a confirmation left standing when it
            // closed would still be there on the way back in.
            _versionCopiedUntil = 0f;
            _version.text = _versionText;

            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        public void Tick()
        {
            if (!IsVisible) return;
            _controlsActive.Tick();

            // UNSCALED, because this is a real second in front of a person rather than a second of
            // anything the game is simulating - and the settings screen opens over a running level.
            if (_versionCopiedUntil > 0f && Time.unscaledTime >= _versionCopiedUntil)
            {
                _versionCopiedUntil = 0f;
                _version.text = _versionText;
            }

            PushCurrentResolution();
            PushCurrentFramerate();
        }

        // Framerate half: the cap the engine holds beside the policy (FramerateReadout). Polled: a refresh
        // rate changes when the window moves to another display, and nothing raises an event for that.
        private void PushCurrentFramerate()
        {
            if (_framerateCurrent == null) return;

            var fps = FramerateReadout.Resolve(QualitySettings.vSyncCount, Application.targetFrameRate,
                Screen.currentResolution.refreshRateRatio.value, Application.isMobilePlatform);
            if (fps == _framerateShown) return;

            _framerateShown = fps;
            _framerateCurrent.text = FramerateReadout.Format(fps, _loc);
        }

        // What the window IS beside what was asked: a dragged size no display mode names falls back to the
        // native row (ResolutionDropdown), and a covering mode ignores the stored pair. Polled from Tick (no
        // event for a drag); the string is rebuilt only on change, so a settled screen allocates nothing.
        private void PushCurrentResolution()
        {
            if (_resolutionCurrent == null) return;

            var width = Screen.width;
            var height = Screen.height;
            if (width == _resolutionShownWidth && height == _resolutionShownHeight) return;

            _resolutionShownWidth = width;
            _resolutionShownHeight = height;
            _resolutionCurrent.text = width + " x " + height;
        }

        // A bug report starts with these three numbers, and reading them off a screen by hand is
        // where the transcription errors come from.
        private void CopyVersion(ClickEvent e)
        {
            GUIUtility.systemCopyBuffer = _versionText;
            _version.text = _loc.Get(VersionCopiedKey);
            _versionCopiedUntil = Time.unscaledTime + VersionCopiedSeconds;
        }

        // Both overrides look the same: the forced value, disabled, with a tooltip naming the argument
        // (TooltipRouter draws on disabled elements). Autosave is fixed per process; saves moves with the
        // service, so it is pushed here.
        private void PushSaves()
        {
            _suppressSaves.label = _loc.Get("settings_other_suppress-game-saves");
            _suppressSaves.SetValueWithoutNotify(_saves.Suppressed);
            _suppressSaves.SetEnabled(!_saves.ForcedByLaunchArgument);
            _suppressSaves.tooltip = _saves.ForcedByLaunchArgument
                ? _loc.Get("settings_other_suppress-game-saves-forced")
                : string.Empty;

            _savesSuppressedIcon.style.display = _saves.Suppressed ? DisplayStyle.Flex : DisplayStyle.None;
            _savesSuppressedIcon.tooltip = _loc.Get("settings_header_saves-suppressed");

            var autosave = _values.GameEditor_Autosave;
            var forced = _values.AutosaveOverride.HasValue;
            autosave.SetEnabled(!forced);
            autosave.tooltip = forced ? _loc.Get("settings_game-editor_autosave-forced") : string.Empty;
        }

        private void PushQuickSetupButton() => _quickSetupButton.text = _loc.Get(QuickSetupButtonKey);

        private void OnSuppressSavesChanged(ChangeEvent<bool> e) => SetSuppressAsync(e.newValue).Forget();

        private async UniTaskVoid SetSuppressAsync(bool on)
        {
            await _savesFlow.SetManualAsync(on);

            // Pushed from the service even when nothing moved: turning it off can be refused, and the
            // toggle must not keep showing a click the service said no to.
            PushSaves();
        }

        // Only an address opens: the same tag carries a hint's KEY in HintWindowView, and a link id that is
        // not a url cannot be shown here, so it is dropped. Same two schemes as that view.
        private void OpenMadeByLink(PointerUpLinkTagEvent e)
        {
            var target = e.linkID;
            if (string.IsNullOrEmpty(target)) return;
            if (!target.StartsWith("https://", StringComparison.Ordinal)
                && !target.StartsWith("http://", StringComparison.Ordinal)) return;

            Application.OpenURL(target);
        }

        private void Close()
        {
            Manager.Back();
        }

        private void Close(ClickEvent e)
        {
            Manager.Back();
        }

        // The folder settings.json itself lives in - the same root every save (levels/, resources/) sits
        // under, which is what a player is actually after when something needs hand-editing or attaching to
        // a bug report. Disabled rather than hidden where the OS has no such thing (mobile/WebGL).
        private void ForceSave()
        {
            _fileLoader.FlushPendingBlocking();
            _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, _gameData.Settings).Forget();
        }

        private void OpenFolder(ClickEvent e)
        {
            PathUtils.OpenFolder(PathUtils.GetSaveRootDirectoryInfo().FullName);
        }

        // Three resets ask (this, ResetControls, KeybindingsView's): the ones a player cannot undo by hand;
        // the five per-tab resets stay un-gated. The modal is app-wide, so INJECTED and never adopted
        // (AddChild would dispose a view this screen does not own).
        private void Reset(ClickEvent e)
        {
            _dangerousAction.Open(_loc.Get(ConfirmResetAllKey), () =>
            {
                _gameData.Settings.Reset();
                GameSavesFlow.ApplyPlatformGraphics(_gameData.Settings.Graphics, _controls.Platform);
                PushAll();
            });
        }

        // One group at a time; Reset() is generated from the model's constructor, so no second table of
        // defaults. Each SAVES EXPLICITLY: many controls are pushed with SetValueWithoutNotify, so callbacks
        // would drop rows. The whole-screen Reset still trusts them.
        private void ResetGeneral(ClickEvent e) => ResetGroup(() => _gameData.Settings.General.Reset());
        private void ResetAudio(ClickEvent e) => ResetGroup(() => _gameData.Settings.Audio.Reset());

        private void ResetGraphics(ClickEvent e) => ResetGroup(() =>
        {
            _gameData.Settings.Graphics.Reset();
            GameSavesFlow.ApplyPlatformGraphics(_gameData.Settings.Graphics, _controls.Platform);
        });

        private void ResetInterface(ClickEvent e) => ResetGroup(() => _gameData.Settings.Interface.Reset());
        private void ResetGameEditor(ClickEvent e) => ResetGroup(() => _gameData.Settings.GameEditor.Reset());

        private void ResetGroup(Action reset)
        {
            reset();

            PushAll();
            _anyChangedRunner.CallAsync();
        }

        // Platform defaults rather than the SDK's neutral ones: a reset that left a desktop on the
        // touchscreen's own defaults would be a reset into an unplayable state.
        private void ResetControls(ClickEvent e)
        {
            _dangerousAction.Open(_loc.Get(ConfirmResetControlsKey), () =>
            {
                _gameData.Settings.Controls = InputPlatformRules.BuildDefaultControls(_controls.Platform);
                _controls.ResetSession();

                PushControls();
                _anyChangedRunner.CallAsync();
            });
        }

        // Selecting is not showing: whoever opens this screen goes through ViewManager, and this only moves
        // the page. An ordinal nothing is authored at is dropped, not clamped - a neighbour would answer a
        // different request.

        /// <summary> Opens one page of the screen. </summary>
        public void SelectTab(SettingsTab tab)
        {
            var index = (int)tab;
            if (_tabs == null || index >= _tabActions.Length) return;

            _tabs.selectedTabIndex = index;
            PushTabActions();
        }

        private void OnActiveTabChanged(Tab previous, Tab current) => PushTabActions();

        // Exactly one of the nine authored header groups is displayed. Driven off the TabView's index, not
        // `current` (null while building); the index is what the authored order is kept in step with.
        private void PushTabActions()
        {
            var index = _tabs?.selectedTabIndex ?? -1;
            for (var i = 0; i < _tabActions.Length; i++)
            {
                if (_tabActions[i] == null) continue;
                _tabActions[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        // By the page's own ScrollView name, not a class over the screen: .settings-section is authored on
        // four pages and a root Query would give every group every section. ui:Tab has no name.
        private FoldoutCollapseGroup BuildSectionGroup(string tab)
        {
            var sections = Root.Q<VisualElement>(tab + "-sections")
                ?.Query<Foldout>(className: "settings-section").ToList();

            return new FoldoutCollapseGroup(Root.Q<Button>(tab + "-collapse-all"), sections);
        }

        private void RefreshFaces()
        {
            foreach (var segment in _segments) segment.Refresh();
            foreach (var chips in _chips) chips.Refresh();

            if (_statsAlignmentPad == null) return;
            var ui = _gameData.Settings.Interface;
            _statsAlignmentPad.SetValueWithoutNotify(new Vector2(ui.StatsAlignmentX, ui.StatsAlignmentY));
            _statsAlignmentPad.SetEnabled(_values.Interface_StatsAlignmentX.enabledSelf);
        }

        // A chip row goes UNDER the field's own row and takes its indent, so it reads as part of the
        // dependent block the field belongs to (`.settings-child`, `.settings-child2`).
        private static ValueChips InsertChips(IntegerField field, params int[] values)
        {
            var chips = new ValueChips(field, values);
            InsertAfterRowOf(field, chips.Root);
            return chips;
        }

        private static XYPad InsertPad(VisualElement lastField, float min, float max)
        {
            var pad = new XYPad { Min = new Vector2(min, min), Max = new Vector2(max, max) };
            InsertAfterRowOf(lastField, pad);
            return pad;
        }

        private static void InsertAfterRowOf(VisualElement field, VisualElement element)
        {
            var row = field?.parent;
            var host = row?.parent;
            if (host == null) return;

            foreach (var name in row.GetClasses())
                if (name.StartsWith("settings-child", StringComparison.Ordinal))
                    element.AddToClassList(name);

            host.Insert(host.IndexOf(row) + 1, element);
        }

        private void PushAll()
        {
            _values.Push();
            PushTabActions();
            PushOrientation();
            PushFramerateEnabled();
            RefreshFaces();
            PushControls();
            _keybindingsView.Push();

            // Read-only, so it is pushed and never pulled: nothing on that tab writes a setting,
            // and it raises no OnAnyChanged for the debounced save to react to.
            _profileView.Push();
        }

        // Framerate rows go dead while vsync is on - an engine rule (Unity ignores targetFrameRate when
        // vSyncCount is non-zero). Stored values are untouched. Called on every settings change: Reset writes
        // the whole model.
        private void PushFramerateEnabled()
        {
            var live = _gameData.Settings.Graphics.Display.VSync == VSyncMode.Off;

            _values.Graphics_FramerateTarget.SetEnabled(live);

            // TWO gates, two questions: vsync decides whether the engine reads a cap, the target whether this
            // number is it. Both here: a row written by two places depends on call order.
            _values.Graphics_FixedFramerate.SetEnabled(
                live && _gameData.Settings.Graphics.FpsTarget == FramerateTarget.Fixed);
        }

        // AFTER Push(), never instead: Push writes the STORED value. On desktop this overwrites the control
        // with the measured shape, leaving the stored value so a phone's choice survives opening the file on
        // a PC.
        private void PushOrientation()
        {
            _values.ShowScreenOrientation(
                OrientationMath.ResolveDisplayed(_controls.Platform,
                    _gameData.Settings.Interface.ScreenOrientation, _orientation.IsPortrait));

            foreach (var segment in _segments) segment.Refresh();
        }

        // The device steering right now, else the first active device in the platform's own order -
        // with no level loaded nothing has resolved yet, and a phone should still open on the
        // touchscreen rather than on nothing.
        private ControlDevice ExpandedDevice()
        {
            var active = _controls.ActiveDevice();
            if (active.HasValue) return active.Value;

            var platform = _controls.Platform;
            foreach (var device in InputPlatformRules.GetDefaultPriority(platform))
                if (InputPlatformRules.IsPermitted(platform, device) &&
                    _gameData.Settings.Controls.GetDevice(device).Active)
                    return device;

            return InputPlatformRules.GetDefaultPriority(platform)[0];
        }

        private void PushControls()
        {
            _controlsActive.Push();
            _controlsCommon.Push();
            _controlsDevice.Push();
        }

        private async UniTask OnAnyChanged(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);

            _gameData.SettingsChanged();
        }
    }
}