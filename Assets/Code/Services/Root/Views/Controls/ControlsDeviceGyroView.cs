using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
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

        public override ControlDevice Device => ControlDevice.DeviceGyro;

        public ControlsDeviceGyroView(GameData gameData, ControlService controls, VisualElement root)
            : base(gameData, controls, root)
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
            FillEnumChoices<GyroAxisMapping>(_axis);
            FillEnumChoices<GyroDashSource>(_dashSource);
            FillEnumChoices<ScreenAnchor>(_dashAnchor);

            _axis.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.AxisMapping = ParseEnum(_axis.value, GyroAxisMapping.RollPitch))).AddTo(Disposables);
            _calibrate.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.CalibrateOnStart = _calibrate.value)).AddTo(Disposables);
            _centerX.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.TiltCenterX = _centerX.value)).AddTo(Disposables);
            _centerY.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.TiltCenterY = _centerY.value)).AddTo(Disposables);
            _tilt.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.MaxTiltAngle = _tilt.value)).AddTo(Disposables);
            _dashSource.SubscribeCallbackValue(_ => Write(() =>
            {
                Settings.DeviceGyro.DashSource = ParseEnum(_dashSource.value, GyroDashSource.AnyScreenTap);
                RefreshDashButton();
            })).AddTo(Disposables);
            _dashAnchor.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.DashButtonAnchor = ParseEnum(_dashAnchor.value, ScreenAnchor.BottomRight))).AddTo(Disposables);
            _dashSize.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.DashButtonSize = _dashSize.value)).AddTo(Disposables);
        }

        protected override void PushImpl()
        {
            var settings = Settings.DeviceGyro;

            _axis.value = settings.AxisMapping.ToString();
            _calibrate.SetValueWithoutNotify(settings.CalibrateOnStart);
            _centerX.SetValueWithoutNotify(settings.TiltCenterX);
            _centerY.SetValueWithoutNotify(settings.TiltCenterY);
            _tilt.SetValueWithoutNotify(settings.MaxTiltAngle);
            _dashSource.value = settings.DashSource.ToString();
            _dashAnchor.value = settings.DashButtonAnchor.ToString();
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
