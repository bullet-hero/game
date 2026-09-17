using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Services.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // The selected row's own tuning, and the only panel that owns other panels: the four knobs every device
    // shares live here, exactly one of the four device panels is shown below them, and the pad-wide block
    // joins whichever of the three gamepad devices is selected.
    //
    // The six are adopted as children rather than resolved through a switch: each one already knows its own
    // ControlDevice, so showing the right one is a comparison rather than a case, and a seventh device
    // would be a registration plus a .uxml with nothing here to change.

    /// <summary>
    /// The device block: shared per-device fields plus whichever device panel the selection calls for.
    /// </summary>
    public class ControlsDeviceView : BaseControlsPanelView
    {
        private readonly Label _title;
        private readonly VisualElement _icon;
        private readonly VisualElement _modeIcon;
        private readonly DropdownField _mode;
        private readonly Slider _sensitivity;
        private readonly Slider _deadZone;
        private readonly Slider _smoothing;
        private readonly Toggle _invertX;
        private readonly Toggle _invertY;

        private readonly List<BaseControlsDevicePanelView> _panels;

        private ControlDevice? _selected;

        // WHICH MODES A DEVICE OFFERS IS NOT THE ENUM, so this cannot be a LocalizedEnumDropdown:
        // the list is rebuilt per selection from ControlDeviceCatalog. The contract it borrows is
        // the one that matters - the row is written from a key and read back by INDEX into this
        // list, never by parsing the text, which stops meaning anything the moment it is translated.
        private readonly List<ControlMode> _modeValues = new();

        public ControlsDeviceView(GameData gameData, ControlService controls,
            ControlsKeyboardMouseView keyboardMouse, ControlsTouchscreenView touchscreen,
            ControlsGamepadView gamepad, ControlsDeviceGyroView deviceGyro, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _title = Root.Q<Label>("controls-device-title");
            _icon = Root.Q<VisualElement>("controls-device-icon");
            _modeIcon = Root.Q<VisualElement>("controls-mode-icon");
            _mode = Root.Q<DropdownField>("controls-mode");
            _sensitivity = Root.Q<Slider>("controls-sensitivity");
            _deadZone = Root.Q<Slider>("controls-dead-zone");
            _smoothing = Root.Q<Slider>("controls-smoothing");
            _invertX = Root.Q<Toggle>("controls-invert-x");
            _invertY = Root.Q<Toggle>("controls-invert-y");

            _panels = new List<BaseControlsDevicePanelView>
            {
                keyboardMouse, touchscreen, gamepad, deviceGyro,
            };

            foreach (var panel in _panels)
                AddChild(panel);
        }

        /// <summary> Every edit made anywhere inside this block, its child panels included. </summary>
        public IObservable<Unit> OnAnyChangedDeep
        {
            get
            {
                var streams = new List<IObservable<Unit>>(_panels.Count + 1) { OnAnyChanged };
                foreach (var panel in _panels)
                    streams.Add(panel.OnAnyChanged);

                return Observable.Merge(streams);
            }
        }

        /// <summary> Shows one device's settings, or hides the whole block when nothing is selected.
        /// Called on selection and whenever the selected device's mode changes. </summary>
        public void Bind(ControlDevice? device)
        {
            _selected = device;
            Push();
        }

        protected override void RegisterImpl()
        {
            // The mode is the one field that changes which OTHER fields mean anything, so changing it
            // re-reads the whole block rather than just writing a value.
            _mode.SubscribeCallbackValue(_ => Write(() =>
            {
                if (!_selected.HasValue) return;

                var index = _mode.index;
                if (index < 0 || index >= _modeValues.Count) return;

                SetMode(_selected.Value, _modeValues[index]);
                Push();
            })).AddTo(Disposables);

            // A language change rewrites the rows, and the row IS the value here - pushing is what
            // rebuilds the list, so it has to happen rather than a repaint of the label.
            if (Text != null) Text.LanguageChanged.Subscribe(_ => Push()).AddTo(Disposables);

            _sensitivity.SubscribeCallbackValue(_ => Write(() => Group.Sensitivity = _sensitivity.value))
                .AddTo(Disposables);
            _deadZone.SubscribeCallbackValue(_ => Write(() => Group.DeadZone = _deadZone.value)).AddTo(Disposables);
            _smoothing.SubscribeCallbackValue(_ => Write(() => Group.Smoothing = _smoothing.value)).AddTo(Disposables);
            _invertX.SubscribeCallbackValue(_ => Write(() => Group.InvertX = _invertX.value)).AddTo(Disposables);
            _invertY.SubscribeCallbackValue(_ => Write(() => Group.InvertY = _invertY.value)).AddTo(Disposables);
        }

        protected override void PushImpl()
        {
            // No selection is a real state now (clicking the selected row again clears it), and the block
            // has nothing to show for it - an empty device panel would read as a device with no settings.
            Display(Root, _selected.HasValue);
            if (!_selected.HasValue) return;

            var group = Group;
            var mode = group.GeneralMode;

            _title.text = Text.GetOr(EnumKeys.Key(_selected.Value),
                Humanize(_selected.Value.ToString()));

            ApplyIconClass(_icon, "controls-device-icon", _selected.Value);
            ApplyIconClass(_modeIcon, "controls-mode-icon", mode);

            _mode.choices = ModeChoices(_selected.Value);
            var modeIndex = _modeValues.IndexOf(mode);
            if (modeIndex >= 0)
            {
                _mode.SetValueWithoutNotify(_mode.choices[modeIndex]);
                _mode.index = modeIndex;
            }

            _sensitivity.SetValueWithoutNotify(group.Sensitivity);
            _deadZone.SetValueWithoutNotify(group.DeadZone);
            _smoothing.SetValueWithoutNotify(group.Smoothing);
            _invertX.SetValueWithoutNotify(group.InvertX);
            _invertY.SetValueWithoutNotify(group.InvertY);

            // Sensitivity multiplies a delta and a dead zone cuts a deflection - each is meaningless in the
            // modes that produce the other.
            Display(_sensitivity, mode == ControlMode.Relative);
            Display(_deadZone, mode != ControlMode.Relative);

            foreach (var panel in _panels)
            {
                var selected = panel.Device == _selected.Value;

                Display(panel.Root, selected);
                if (selected) panel.Bind(mode);
            }
        }

        // Fills _modeValues alongside the captions, and that pairing is the whole contract: the row a
        // player picks is looked up in this list by its index, so the two must be built together and
        // in the same order.
        private List<string> ModeChoices(ControlDevice device)
        {
            var supported = ControlDeviceCatalog.GetSupportedModes(device);
            var choices = new List<string>();

            _modeValues.Clear();
            foreach (ControlMode mode in Enum.GetValues(typeof(ControlMode)))
            {
                if ((supported & ControlDeviceInfo.ToMask(mode)) == 0) continue;

                _modeValues.Add(mode);
                choices.Add(Localized(mode));
            }

            return choices;
        }

        // The one place a device's own mode enum is written from the shared vocabulary. Their values line
        // up at 0/1/2 by design, so this is a cast per group - but a device that later drops a mode makes
        // exactly this call illegal for that device and nowhere else.
        private void SetMode(ControlDevice device, ControlMode mode)
        {
            switch (Settings.GetDevice(device))
            {
                case KeyboardMouseControlsSettings keyboardMouse:
                    keyboardMouse.Mode = (KeyboardMouseControlMode)mode; break;
                case TouchscreenControlsSettings touchscreen:
                    touchscreen.Mode = (TouchscreenControlMode)mode; break;
                case GamepadControlsSettings gamepad:
                    gamepad.Mode = (GamepadControlMode)mode; break;
                case DeviceGyroControlsSettings deviceGyro:
                    deviceGyro.Mode = (DeviceGyroControlMode)mode; break;
            }
        }

        private BaseDeviceControlsSettings Group => Settings.GetDevice(_selected.Value);
    }
}