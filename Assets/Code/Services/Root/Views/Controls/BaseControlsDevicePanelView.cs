using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Services.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Elements;
using BH.Services.Shared.UI;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // ONE FOLDOUT PER DEVICE, ALL OF THEM SHOWN AT ONCE. This used to be a priority list that picked one
    // device and a single block below it that re-bound itself to whichever row was selected; the list
    // went with the priority setting, and with it the only reason to show one device at a time. So the
    // fields every device shares (Active, the mode, the five knobs) moved down into this base and are
    // instanced once per device from ControlsDeviceCommon.uxml - four copies of the same names, each
    // queried from its own panel root, never from the screen's.
    //
    // The mode still decides which of the device's OWN fields mean anything (a dead zone means nothing
    // to a delta, an on-screen stick exists only in Direction), so a subclass reads Mode in PushOwn and
    // this base re-pushes the whole panel whenever the mode dropdown changes.

    /// <summary>
    /// Base of the four per-device panels: a foldout titled with the device, its Active checkbox, the
    /// platform note, the mode and the shared knobs, then whatever the subclass adds.
    /// </summary>
    public abstract class BaseControlsDevicePanelView : BaseControlsPanelView
    {
        private const string UnsupportedKey = "settings_controls_unsupported-note";

        private readonly Foldout _foldout;
        private readonly VisualElement _headerIcon;
        private readonly Toggle _active;
        private readonly Label _unsupported;
        private readonly VisualElement _modeIcon;
        private readonly DropdownField _mode;
        private readonly Slider _sensitivity;
        private readonly Slider _deadZone;
        private readonly Slider _smoothing;
        private readonly Toggle _invertX;
        private readonly Toggle _invertY;

        // The mode as segments (two or three of them per device) and the dead zone drawn under its
        // slider - see SegmentedDropdown and StickCurvePreview for why each is a face rather than a
        // second control.
        private readonly SegmentedDropdown _modeSegments;
        private readonly StickCurvePreview _curvePreview;

        // WHICH MODES A DEVICE OFFERS IS NOT THE ENUM, so this cannot be a LocalizedEnumDropdown: the
        // list comes from ControlDeviceCatalog (the motion sensor has no Relative). The row is written
        // from a key and read back by INDEX into this list, never by parsing the translated text.
        private readonly List<ControlMode> _modeValues = new();

        protected ControlMode Mode { get; private set; }

        /// <summary> Which device this panel edits. </summary>
        public abstract ControlDevice Device { get; }

        protected BaseControlsDevicePanelView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _foldout = Root.Q<Foldout>("controls-device-foldout");
            _active = Root.Q<Toggle>("controls-device-active");
            _unsupported = Root.Q<Label>("controls-device-unsupported");
            _modeIcon = Root.Q<VisualElement>("controls-mode-icon");
            _mode = Root.Q<DropdownField>("controls-mode");
            _sensitivity = Root.Q<Slider>("controls-sensitivity");
            _deadZone = Root.Q<Slider>("controls-dead-zone");
            _smoothing = Root.Q<Slider>("controls-smoothing");
            _invertX = Root.Q<Toggle>("controls-invert-x");
            _invertY = Root.Q<Toggle>("controls-invert-y");

            // The device's picture goes INTO the header, after the fold arrow. Picking is off, so a click
            // on it is a click on the header and folds like any other.
            _headerIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _headerIcon.AddToClassList("controls-foldout-icon");
            _foldout?.Q(className: Foldout.inputUssClassName)?.Insert(1, _headerIcon);

            _modeSegments = new SegmentedDropdown(_mode);

            _curvePreview = new StickCurvePreview();
            _deadZone.parent.Insert(_deadZone.parent.IndexOf(_deadZone) + 1, _curvePreview);
        }

        /// <summary> The response curve this device shapes its deflection with; 1 is linear. Only the
        /// gamepad has one. </summary>
        protected virtual float PreviewCurve => 1f;

        /// <summary> Redraws the curve preview from the model. </summary>
        protected void PushCurvePreview() => _curvePreview.Set(Group.DeadZone, PreviewCurve);

        protected BaseDeviceControlsSettings Group => Settings.GetDevice(Device);

        /// <summary> Opens or folds this device's section. View state only - nothing is saved. </summary>
        public void SetExpanded(bool expanded)
        {
            if (_foldout != null) _foldout.value = expanded;
        }

        protected sealed override void RegisterImpl()
        {
            _active.SubscribeCallbackValue(_ => OnActiveChanged()).AddTo(Disposables);

            // The mode is the one field that changes which OTHER fields mean anything, so changing it
            // re-reads the whole panel rather than just writing a value.
            _mode.SubscribeCallbackValue(_ => Write(() =>
            {
                var index = _mode.index;
                if (index < 0 || index >= _modeValues.Count) return;

                SetMode(_modeValues[index]);
                Push();
            })).AddTo(Disposables);

            // A language change rewrites the mode rows and the header, and the row IS the value here.
            if (Text != null) Text.LanguageChanged.Subscribe(_ => Push()).AddTo(Disposables);

            _sensitivity.SubscribeCallbackValue(_ => Write(() => Group.Sensitivity = _sensitivity.value))
                .AddTo(Disposables);
            _deadZone.SubscribeCallbackValue(_ => Write(() => Group.DeadZone = _deadZone.value)).AddTo(Disposables);
            _deadZone.SubscribeCallbackValue(_ => PushCurvePreview()).AddTo(Disposables);
            _modeSegments.AddTo(Disposables);
            _smoothing.SubscribeCallbackValue(_ => Write(() => Group.Smoothing = _smoothing.value)).AddTo(Disposables);
            _invertX.SubscribeCallbackValue(_ => Write(() => Group.InvertX = _invertX.value)).AddTo(Disposables);
            _invertY.SubscribeCallbackValue(_ => Write(() => Group.InvertY = _invertY.value)).AddTo(Disposables);

            RegisterOwn();
        }

        protected sealed override void PushImpl()
        {
            var group = Group;
            Mode = group.GeneralMode;

            if (_foldout != null) _foldout.text = Localized(Device);
            ApplyIconClass(_headerIcon, "controls-device-icon", Device);
            ApplyIconClass(_modeIcon, "controls-mode-icon", Mode);

            // A device this platform does not permit keeps its foldout - a missing section reads as the
            // game having lost the feature - and says so in its first line, with its checkbox disabled.
            var permitted = InputPlatformRules.IsPermitted(Controls.Platform, Device);
            _active.SetValueWithoutNotify(group.Active);
            _active.SetEnabled(permitted);

            Display(_unsupported, !permitted);
            if (!permitted)
            {
                // Smart Format, so the two names can swap order in a language that needs them the
                // other way round - which Russian does for this sentence.
                _unsupported.text = Text.Get(UnsupportedKey, Localized(Controls.Platform), Localized(Device));
            }

            _mode.choices = ModeChoices();
            var modeIndex = _modeValues.IndexOf(Mode);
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

            // Sensitivity multiplies a delta and a dead zone cuts a deflection - each is meaningless in
            // the modes that produce the other. The motion sensor is the exception: its sensitivity is
            // how far a tilt reaches, in every mode it has.
            Display(_sensitivity, Mode == ControlMode.Relative || Device == ControlDevice.DeviceGyro);
            Display(_deadZone, Mode != ControlMode.Relative);
            Display(_curvePreview, Mode != ControlMode.Relative);
            _modeSegments.Refresh();
            PushCurvePreview();

            PushOwn();
        }

        /// <summary> Subscribe this device's own fields once. </summary>
        protected abstract void RegisterOwn();

        /// <summary> Write this device's own fields; <see cref="Mode"/> is already current. </summary>
        protected abstract void PushOwn();

        // The second of the three places the "at least one active device" invariant is enforced (the SDK
        // rule and settings load are the others): the last remaining checkbox refuses to clear, because a
        // player who clears it can no longer steer anything, including back to this screen.
        private void OnActiveChanged()
        {
            if (IsPushing) return;

            var wanted = _active.value;
            if (!wanted && !AnyOtherActive())
            {
                _active.SetValueWithoutNotify(true);
                return;
            }

            Group.Active = wanted;
            MarkChanged();
        }

        private bool AnyOtherActive()
        {
            foreach (var other in ControlDeviceCatalog.Devices)
            {
                if (other == Device) continue;
                if (!InputPlatformRules.IsPermitted(Controls.Platform, other)) continue;
                if (Settings.GetDevice(other).Active) return true;
            }

            return false;
        }

        // Fills _modeValues alongside the captions, and that pairing is the whole contract: the row a
        // player picks is looked up in this list by its index, so the two are built together.
        private List<string> ModeChoices()
        {
            var supported = ControlDeviceCatalog.GetSupportedModes(Device);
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
        // up at 0/1/2 by design, so this is a cast per group; the choices above never offer a mode the
        // device does not have, which is what keeps the motion sensor's missing Relative unreachable.
        private void SetMode(ControlMode mode)
        {
            switch (Group)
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
    }
}