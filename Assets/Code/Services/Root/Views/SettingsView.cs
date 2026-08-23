using System;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Shared;
using BH.Services.Shared.Localization;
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

        private readonly AsyncRunner _anyChangedRunner;

        private readonly CompositeDisposable _disposables;

        public SettingsView(KeybindingsService keybindings, GameData gameData,
            FileLoaderService fileLoader, ControlService controls,
            ControlsActiveView controlsActive, ControlsCommonView controlsCommon,
            ControlsPriorityView controlsPriority, ControlsUnsupportedView controlsUnsupported,
            ControlsDeviceView controlsDevice, KeybindingsView keybindingsView, ILocalizedText loc,
            VisualElement root) : base(root)
        {
            _loc = loc;
            _keybindings = keybindings;
            _gameData = gameData;
            _fileLoader = fileLoader;
            _controls = controls;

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

            AddChild(controlsActive);
            AddChild(controlsCommon);
            AddChild(controlsPriority);
            AddChild(controlsUnsupported);
            AddChild(controlsDevice);
            AddChild(keybindingsView);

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
            _values.OnAnyChanged.Subscribe(_ => _anyChangedRunner.CallAsync()).AddTo(_disposables);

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
            PushControls();
            _keybindingsView.Push();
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
