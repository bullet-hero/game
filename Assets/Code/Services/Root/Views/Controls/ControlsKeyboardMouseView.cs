using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;
using MouseButton = BH.SDK.Models.Enums.Controls.MouseButton;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// Keyboard and mouse: the hold-to-follow pair, the two mouse dashes, and the dash keys.
    /// </summary>
    public class ControlsKeyboardMouseView : BaseControlsDevicePanelView
    {
        private readonly Toggle _requireHold;
        private readonly DropdownField _holdButton;
        private readonly DropdownField _dashButton;
        private readonly Toggle _dashDoubleClick;
        private readonly Slider _doubleClickTime;
        private readonly Toggle _hideCursorAbsolute;
        private readonly Toggle _hideCursorRelative;
        private readonly VisualElement _dashKeys;

        public override ControlDevice Device => ControlDevice.KeyboardMouse;

        public ControlsKeyboardMouseView(GameData gameData, ControlService controls, VisualElement root)
            : base(gameData, controls, root)
        {
            _requireHold = Root.Q<Toggle>("controls-km-require-hold");
            _holdButton = Root.Q<DropdownField>("controls-km-hold-button");
            _dashButton = Root.Q<DropdownField>("controls-km-dash-button");
            _dashDoubleClick = Root.Q<Toggle>("controls-km-dash-double-click");
            _doubleClickTime = Root.Q<Slider>("controls-km-double-click-time");
            _hideCursorAbsolute = Root.Q<Toggle>("controls-km-hide-cursor-abs");
            _hideCursorRelative = Root.Q<Toggle>("controls-km-hide-cursor-rel");
            _dashKeys = Root.Q<VisualElement>("controls-km-dash-keys");
        }

        protected override void RegisterImpl()
        {
            FillEnumChoices<MouseButton>(_holdButton);
            FillEnumChoices<MouseButton>(_dashButton);

            _requireHold.SubscribeCallbackValue(_ => Write(() =>
                Settings.KeyboardMouse.RequireHold = _requireHold.value)).AddTo(Disposables);
            _holdButton.SubscribeCallbackValue(_ => Write(() =>
                Settings.KeyboardMouse.HoldButton = ParseEnum(_holdButton.value, MouseButton.Left))).AddTo(Disposables);
            _dashButton.SubscribeCallbackValue(_ => Write(() =>
                Settings.KeyboardMouse.DashButton = ParseEnum(_dashButton.value, MouseButton.Right))).AddTo(Disposables);
            _dashDoubleClick.SubscribeCallbackValue(_ => Write(() =>
                Settings.KeyboardMouse.DashOnDoubleClick = _dashDoubleClick.value)).AddTo(Disposables);
            _doubleClickTime.SubscribeCallbackValue(_ => Write(() =>
                Settings.KeyboardMouse.DoubleClickTime = _doubleClickTime.value)).AddTo(Disposables);
            _hideCursorAbsolute.SubscribeCallbackValue(_ => Write(() =>
                Settings.KeyboardMouse.CursorHideAbsolute = _hideCursorAbsolute.value)).AddTo(Disposables);
            _hideCursorRelative.SubscribeCallbackValue(_ => Write(() =>
                Settings.KeyboardMouse.CursorHideRelative = _hideCursorRelative.value)).AddTo(Disposables);

            BuildMask(_dashKeys, () => Settings.KeyboardMouse.DashKeys,
                value => Settings.KeyboardMouse.DashKeys = value);
        }

        protected override void PushImpl()
        {
            var settings = Settings.KeyboardMouse;

            _requireHold.SetValueWithoutNotify(settings.RequireHold);
            _holdButton.value = settings.HoldButton.ToString();
            _dashButton.value = settings.DashButton.ToString();
            _dashDoubleClick.SetValueWithoutNotify(settings.DashOnDoubleClick);
            _doubleClickTime.SetValueWithoutNotify(settings.DoubleClickTime);
            _hideCursorAbsolute.SetValueWithoutNotify(settings.CursorHideAbsolute);
            _hideCursorRelative.SetValueWithoutNotify(settings.CursorHideRelative);

            // Holding a button to steer is a CURSOR-mode idea, both of them: Direction mode is WASD and
            // has no cursor to hold anything for, and showing the pair there teaches a player that half
            // the controls do nothing.
            var cursorMode = Mode != ControlMode.Direction;

            Display(_requireHold, cursorMode);
            Display(_holdButton, cursorMode);

            // One row per mode rather than one shared row: the two default apart on purpose (see the
            // settings' own comment), so a player switching modes must not carry the other's answer over.
            Display(_hideCursorAbsolute, Mode == ControlMode.Absolute);
            Display(_hideCursorRelative, Mode == ControlMode.Relative);
        }
    }
}
