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
    /// The device's own motion sensor: how a phone with no buttons dashes. How far a tilt reaches is the
    /// shared Sensitivity slider; rest is the phone lying flat, so there is nothing to calibrate.
    /// </summary>
    public class ControlsDeviceGyroView : BaseControlsDevicePanelView
    {
        private readonly DropdownField _dashSource;
        private readonly DropdownField _dashAnchor;
        private readonly Slider _dashSize;

        private LocalizedEnumDropdown<GyroDashSource> _dashSourceChoices;
        private LocalizedEnumDropdown<ScreenAnchor> _dashAnchorChoices;

        public override ControlDevice Device => ControlDevice.DeviceGyro;

        public ControlsDeviceGyroView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _dashSource = Root.Q<DropdownField>("controls-gyro-dash-source");
            _dashAnchor = Root.Q<DropdownField>("controls-gyro-dash-anchor");
            _dashSize = Root.Q<Slider>("controls-gyro-dash-size");
        }

        protected override void RegisterOwn()
        {
            _dashSourceChoices = LocalizedDropdown<GyroDashSource>(_dashSource, value =>
            {
                Settings.DeviceGyro.DashSource = value;
                RefreshDashButton();
            });
            _dashAnchorChoices = LocalizedDropdown<ScreenAnchor>(_dashAnchor,
                value => Settings.DeviceGyro.DashButtonAnchor = value);

            _dashSize.SubscribeCallbackValue(_ => Write(() =>
                Settings.DeviceGyro.DashButtonSize = _dashSize.value)).AddTo(Disposables);
        }

        protected override void PushOwn()
        {
            var settings = Settings.DeviceGyro;

            _dashSourceChoices.SetValueWithoutNotify(settings.DashSource);
            _dashAnchorChoices.SetValueWithoutNotify(settings.DashButtonAnchor);
            _dashSize.SetValueWithoutNotify(settings.DashButtonSize);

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