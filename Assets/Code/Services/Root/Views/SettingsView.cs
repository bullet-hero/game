using System;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Root.Views.Statistics;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Utils;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Views
{
    // Two shapes of settings UI on one screen. The flat tabs bind through SettingsValues, one line per
    // field; the Controls tab is four adopted panel views (and the device panel adopts seven more), because
    // a reorderable list, mode-dependent fields and a live readout do not fit that shape.
    //
    // Everything here still saves in exactly one place: every binder raises OnAnyChanged and this screen
    // debounces the single write. A panel that saved for itself would turn one settings edit into six file
    // writes.
    //
    // ITickable exists for the Controls tab's "Active now" rows alone - the resolver's answer is produced
    // by asking - and is guarded on IsVisible, so a closed settings screen resolves nothing.

    public class SettingsView : ViewParent, ITickable
    {
        private readonly KeybindingsService _keybindings;
        private readonly GameData _gameData;
        private readonly ILocalizedText _loc;
        private readonly FileLoaderService _fileLoader;
        private readonly ControlService _controls;
        private readonly OrientationService _orientation;

        private readonly Button _back;
        private readonly Button _reset;
        private readonly Button _openFolder;
        private readonly Button _resetControls;

        private readonly SettingsValues _values;

        private readonly ControlsActiveView _controlsActive;
        private readonly ControlsCommonView _controlsCommon;
        private readonly ControlsPriorityView _controlsPriority;
        private readonly ControlsUnsupportedView _controlsUnsupported;
        private readonly ControlsDeviceView _controlsDevice;
        private readonly KeybindingsView _keybindingsView;
        private readonly ProfileView _profileView;
        private readonly CacheCleanupView _cacheCleanupView;

        private readonly AsyncRunner _anyChangedRunner;

        private readonly CompositeDisposable _disposables;

        public SettingsView(KeybindingsService keybindings, GameData gameData,
            FileLoaderService fileLoader, ControlService controls, OrientationService orientation,
            ControlsActiveView controlsActive, ControlsCommonView controlsCommon,
            ControlsPriorityView controlsPriority, ControlsUnsupportedView controlsUnsupported,
            ControlsDeviceView controlsDevice, KeybindingsView keybindingsView,
            ProfileView profileView, CacheCleanupView cacheCleanupView, ILocalizedText loc,
            VisualElement root) : base(root)
        {
            _loc = loc;
            _keybindings = keybindings;
            _gameData = gameData;
            _fileLoader = fileLoader;
            _controls = controls;
            _orientation = orientation;

            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
            _openFolder = Root.Q<Button>("general-open-folder");
            _resetControls = Root.Q<Button>("controls-reset");

            _values = new SettingsValues(gameData, _loc, Root);

            _controlsActive = controlsActive;
            _controlsCommon = controlsCommon;
            _controlsPriority = controlsPriority;
            _controlsUnsupported = controlsUnsupported;
            _controlsDevice = controlsDevice;
            _keybindingsView = keybindingsView;
            _profileView = profileView;
            _cacheCleanupView = cacheCleanupView;

            AddChild(controlsActive);
            AddChild(controlsCommon);
            AddChild(controlsPriority);
            AddChild(controlsUnsupported);
            AddChild(controlsDevice);
            AddChild(keybindingsView);
            AddChild(profileView);

            // The Other tab's storage rows. Adopted here for the reason every unmanaged view here is:
            // nothing else runs its InitializeImpl, and without it its four buttons are inert.
            AddChild(cacheCleanupView);

            _anyChangedRunner = new AsyncRunner(OnAnyChanged);

            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _back.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _reset.SubscribeCallback<ClickEvent>(Reset).AddTo(_disposables);
            _openFolder.SubscribeCallback<ClickEvent>(OpenFolder).AddTo(_disposables);
            _resetControls.SubscribeCallback<ClickEvent>(ResetControls).AddTo(_disposables);

            _values.Push();
            _values.Register();
            _values.AddTo(_disposables);
            _values.OnAnyChanged.Subscribe(_ =>
            {
                PushFramerateEnabled();
                _anyChangedRunner.CallAsync();
            }).AddTo(_disposables);

            _controlsActive.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _controlsCommon.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _controlsPriority.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _controlsUnsupported.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _controlsDevice.OnAnyChangedDeep.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);
            _keybindingsView.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);

            // The list decides which device the block below it shows - selection and a changed mode both
            // arrive here, since the panel's own fields depend on that mode.
            _controlsPriority.DeviceSelected.Subscribe(OnDeviceSelected).AddTo(_disposables);
            OnDeviceSelected(_controlsPriority.Selected);

            _anyChangedRunner.AddTo(_disposables);

            _openFolder.SetEnabled(PathUtils.CanOpenFolder);

            // Two platform gates, and they point opposite ways on purpose. Orientation is a
            // phone setting: a monitor cannot be turned from inside the game, so on desktop the
            // row becomes an instrument reporting the window's own shape (see PushOrientation).
            // The three display rows are the mirror image - a phone has one window and it is the
            // screen, so there is nothing there for them to configure.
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
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();

            PushAll();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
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
        private void OpenFolder(ClickEvent e)
        {
            PathUtils.OpenFolder(PathUtils.GetSaveRootDirectoryInfo().FullName);
        }

        private void Reset(ClickEvent e)
        {
            _gameData.Settings.Reset();
            PushAll();
        }

        // Platform defaults rather than the SDK's neutral ones: a reset that left a desktop on the
        // touchscreen's own defaults would be a reset into an unplayable state.
        private void ResetControls(ClickEvent e)
        {
            _gameData.Settings.Controls = InputPlatformRules.BuildDefaultControls(_controls.Platform);
            _controls.ResetSession();

            PushControls();
            _anyChangedRunner.CallAsync();
        }

        private void PushAll()
        {
            _values.Push();
            PushOrientation();
            PushFramerateEnabled();
            PushControls();
            _keybindingsView.Push();

            // Read-only, so it is pushed and never pulled: nothing on that tab writes a setting,
            // and it raises no OnAnyChanged for the debounced save to react to.
            _profileView.Push();
        }

        // The framerate rows go dead while vsync is on, and this is a readout of an ENGINE rule
        // rather than a choice this screen makes: Unity ignores Application.targetFrameRate whenever
        // QualitySettings.vSyncCount is non-zero, so leaving them live would offer a cap that does
        // nothing. The stored values are untouched, so turning vsync back off restores the policy
        // the player had - the same discipline PushOrientation keeps on desktop.
        //
        // Called on every settings change rather than on the vsync row alone: Reset writes the whole
        // model at once, and one gate re-evaluated from the model cannot miss a path that did.
        private void PushFramerateEnabled()
        {
            var live = _gameData.Settings.Graphics.Display.VSync == VSyncMode.Off;

            _values.Graphics_FramerateTarget.SetEnabled(live);
            _values.Graphics_FixedFramerate.SetEnabled(live);
        }

        // AFTER Push(), never instead of it: Push writes the STORED value, and on a platform
        // that honours it that is the right answer. On desktop this then overwrites the control
        // with the measured one - without touching the stored value, so an orientation chosen on
        // a phone survives the same settings file being opened on a PC.
        private void PushOrientation()
        {
            _values.ShowScreenOrientation(
                OrientationMath.ResolveDisplayed(_controls.Platform,
                    _gameData.Settings.Interface.ScreenOrientation, _orientation.IsPortrait));
        }

        private void PushControls()
        {
            _controlsActive.Push();
            _controlsCommon.Push();
            _controlsPriority.Push();

            OnDeviceSelected(_controlsPriority.Selected);
        }

        // The banner and the device block follow one selection: a device this platform does not permit
        // still shows its settings, with the banner above them saying they do nothing here.
        private void OnDeviceSelected(ControlDevice? device)
        {
            _controlsUnsupported.Bind(device);
            _controlsDevice.Bind(device);
        }

        private async UniTask OnAnyChanged(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);

            _gameData.SettingsChanged();
        }
    }
}
