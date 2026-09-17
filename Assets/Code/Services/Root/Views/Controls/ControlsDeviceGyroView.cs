using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Localization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// The device's own motion sensor: calibration, tilt range, and how a phone with no buttons dashes.
    /// </summary>
    public class ControlsDeviceGyroView : BaseControlsDevicePanelView
    {
        private readonly DropdownField _axis;
        private readonly Toggle _calibrate;
        private readonly Slider _centerX;
        private readonly Slider _centerY;
        private readonly Slider _tilt;
        private readonly DropdownField _dashSource;
        private readonly DropdownField _dashAnchor;
        private readonly Slider _dashSize;

        private LocalizedEnumDropdown<GyroAxisMapping> _axisChoices;
        private LocalizedEnumDropdown<GyroDashSource> _dashSourceChoices;
        private LocalizedEnumDropdown<ScreenAnchor> _dashAnchorChoices;

        public override ControlDevice Device => ControlDevice.DeviceGyro;

        public ControlsDeviceGyroView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _axis = Root.Q<DropdownField>("controls-gyro-axis");
            _calibrate = Root.Q<Toggle>("controls-gyro-calibrate");
            _centerX = Root.Q<Slider>("controls-gyro-center-x");
            _centerY = Root.Q<Slider>("controls-gyro-center-y");
            _tilt = Root.Q<Slider>("controls-gyro-tilt");
            _dashSource = Root.Q<DropdownField>("controls-gyro-dash-source");
            _dashAnchor = Root.Q<DropdownField>("controls-gyro-dash-anchor");
            _dashSize = Root.Q<Slider>("controls-gyro-dash-size");
        }

        protected override void RegisterImpl()
        {
            _axisChoices = LocalizedDropdown<GyroAxisMapping>(_axis,
                value => Settings.DeviceGyro.AxisMapping = value);
            _dashSourceChoices = LocalizedDropdown<GyroDashSource>(_dashSource, value =>
            {
                Settings.DeviceGyro.DashSource = value;
                RefreshDashButton();
            });
            _dashAnchorChoices = LocalizedDropdown<ScreenAnchor>(_dashAnchor,
                value => Settings.DeviceGyro.DashButtonAnchor = value);

            _calibrate.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.CalibrateOnStart = _calibrate.value)).AddTo(Disposables);
            _centerX.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.TiltCenterX = _centerX.value)).AddTo(Disposables);
            _centerY.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.TiltCenterY = _centerY.value)).AddTo(Disposables);
            _tilt.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.MaxTiltAngle = _tilt.value)).AddTo(Disposables);
            _dashSize.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.DashButtonSize = _dashSize.value)).AddTo(Disposables);
        }

        protected override void PushImpl()
        {
            var settings = Settings.DeviceGyro;

            _axisChoices.SetValueWithoutNotify(settings.AxisMapping);
            _calibrate.SetValueWithoutNotify(settings.CalibrateOnStart);
            _centerX.SetValueWithoutNotify(settings.TiltCenterX);
            _centerY.SetValueWithoutNotify(settings.TiltCenterY);
            _tilt.SetValueWithoutNotify(settings.MaxTiltAngle);
            _dashSourceChoices.SetValueWithoutNotify(settings.DashSource);
            _dashAnchorChoices.SetValueWithoutNotify(settings.DashButtonAnchor);
            _dashSize.SetValueWithoutNotify(settings.DashButtonSize);

            // The stored centre is what calibration would overwrite, so it is only editable while nothing
            // recalibrates it out from under the player.
            _centerX.SetEnabled(!settings.CalibrateOnStart);
            _centerY.SetEnabled(!settings.CalibrateOnStart);

            RefreshDashButton();
        }

        private void RefreshDashButton()
        {
            var hasButton = Settings.DeviceGyro.DashSource == GyroDashSource.ScreenButton;

            Display(_dashAnchor, hasButton);
            Display(_dashSize, hasButton);
        }
    }
}
