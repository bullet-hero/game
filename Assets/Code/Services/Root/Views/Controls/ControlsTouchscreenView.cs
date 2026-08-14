using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// The touchscreen: the finger offset, the dash gestures, and the on-screen layout Direction mode
    /// draws.
    /// </summary>
    public class ControlsTouchscreenView : BaseControlsDevicePanelView
    {
        private readonly Slider _offsetX;
        private readonly Slider _offsetY;
        private readonly Toggle _dashSecondFinger;
        private readonly Toggle _dashDoubleTap;
        private readonly Slider _doubleTapTime;
        private readonly Slider _tapTravel;
        private readonly DropdownField _handedness;

        private readonly VisualElement _directionGroup;
        private readonly DropdownField _joystickAnchor;
        private readonly Slider _joystickSize;
        private readonly Slider _joystickTravel;
        private readonly Toggle _joystickDynamic;
        private readonly DropdownField _dashAnchor;
        private readonly Slider _dashSize;

        public override ControlDevice Device => ControlDevice.Touchscreen;

        public ControlsTouchscreenView(GameData gameData, ControlService controls, VisualElement root)
            : base(gameData, controls, root)
        {
            _offsetX = Root.Q<Slider>("controls-touch-finger-offset-x");
            _offsetY = Root.Q<Slider>("controls-touch-finger-offset-y");
            _dashSecondFinger = Root.Q<Toggle>("controls-touch-dash-second-finger");
            _dashDoubleTap = Root.Q<Toggle>("controls-touch-dash-double-tap");
            _doubleTapTime = Root.Q<Slider>("controls-touch-double-tap-time");
            _tapTravel = Root.Q<Slider>("controls-touch-tap-travel");
            _handedness = Root.Q<DropdownField>("controls-touch-handedness");

            _directionGroup = Root.Q<VisualElement>("controls-touch-direction-group");
            _joystickAnchor = Root.Q<DropdownField>("controls-touch-joystick-anchor");
            _joystickSize = Root.Q<Slider>("controls-touch-joystick-size");
            _joystickTravel = Root.Q<Slider>("controls-touch-joystick-travel");
            _joystickDynamic = Root.Q<Toggle>("controls-touch-joystick-dynamic");
            _dashAnchor = Root.Q<DropdownField>("controls-touch-dash-anchor");
            _dashSize = Root.Q<Slider>("controls-touch-dash-size");
        }

        protected override void RegisterImpl()
        {
            FillEnumChoices<Handedness>(_handedness);
            FillEnumChoices<ScreenAnchor>(_joystickAnchor);
            FillEnumChoices<ScreenAnchor>(_dashAnchor);

            _offsetX.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.FingerOffsetX = _offsetX.value)).AddTo(Disposables);
            _offsetY.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.FingerOffsetY = _offsetY.value)).AddTo(Disposables);
            _dashSecondFinger.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DashOnSecondFinger = _dashSecondFinger.value)).AddTo(Disposables);
            _dashDoubleTap.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DashOnDoubleTap = _dashDoubleTap.value)).AddTo(Disposables);
            _doubleTapTime.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DoubleTapTime = _doubleTapTime.value)).AddTo(Disposables);
            _tapTravel.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.TapMaxTravel = _tapTravel.value)).AddTo(Disposables);
            _handedness.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.Handedness = ParseEnum(_handedness.value, Handedness.Right))).AddTo(Disposables);

            _joystickAnchor.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.JoystickAnchor = ParseEnum(_joystickAnchor.value, ScreenAnchor.BottomLeft))).AddTo(Disposables);
            _joystickSize.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.JoystickSize = _joystickSize.value)).AddTo(Disposables);
            _joystickTravel.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.JoystickTravel = _joystickTravel.value)).AddTo(Disposables);
            _joystickDynamic.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.JoystickDynamicOrigin = _joystickDynamic.value)).AddTo(Disposables);
            _dashAnchor.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DashButtonAnchor = ParseEnum(_dashAnchor.value, ScreenAnchor.BottomRight))).AddTo(Disposables);
            _dashSize.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DashButtonSize = _dashSize.value)).AddTo(Disposables);
        }

        protected override void PushImpl()
        {
            var settings = Settings.Touchscreen;

            _offsetX.SetValueWithoutNotify(settings.FingerOffsetX);
            _offsetY.SetValueWithoutNotify(settings.FingerOffsetY);
            _dashSecondFinger.SetValueWithoutNotify(settings.DashOnSecondFinger);
            _dashDoubleTap.SetValueWithoutNotify(settings.DashOnDoubleTap);
            _doubleTapTime.SetValueWithoutNotify(settings.DoubleTapTime);
            _tapTravel.SetValueWithoutNotify(settings.TapMaxTravel);
            _handedness.value = settings.Handedness.ToString();

            _joystickAnchor.value = settings.JoystickAnchor.ToString();
            _joystickSize.SetValueWithoutNotify(settings.JoystickSize);
            _joystickTravel.SetValueWithoutNotify(settings.JoystickTravel);
            _joystickDynamic.SetValueWithoutNotify(settings.JoystickDynamicOrigin);
            _dashAnchor.value = settings.DashButtonAnchor.ToString();
            _dashSize.SetValueWithoutNotify(settings.DashButtonSize);

            // The offset keeps the thumb off the avatar, which only matters when the finger IS the cursor;
            // the on-screen layout only exists where there is one to draw.
            Display(_offsetX, Mode == ControlMode.Absolute);
            Display(_offsetY, Mode == ControlMode.Absolute);
            Display(_directionGroup, Mode == ControlMode.Direction);
        }
    }
}
