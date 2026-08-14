using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// A gamepad: which stick steers, how its deflection is shaped, and which buttons dash.
    /// </summary>
    public class ControlsGamepadView : BaseControlsDevicePanelView
    {
        private readonly DropdownField _stick;
        private readonly Slider _responseCurve;
        private readonly VisualElement _dashButtons;

        public override ControlDevice Device => ControlDevice.Gamepad;

        public ControlsGamepadView(GameData gameData, ControlService controls, VisualElement root)
            : base(gameData, controls, root)
        {
            _stick = Root.Q<DropdownField>("controls-pad-stick");
            _responseCurve = Root.Q<Slider>("controls-pad-response-curve");
            _dashButtons = Root.Q<VisualElement>("controls-gamepad-dash-buttons");
        }

        protected override void RegisterImpl()
        {
            FillEnumChoices<MotionStick>(_stick);

            _stick.SubscribeCallbackValue(_ => Write(() =>
                Settings.Gamepad.MotionStick = ParseEnum(_stick.value, MotionStick.Left))).AddTo(Disposables);
            _responseCurve.SubscribeCallbackValue(_ => Write(() =>
                Settings.Gamepad.ResponseCurve = _responseCurve.value)).AddTo(Disposables);

            BuildMask(_dashButtons, () => Settings.Gamepad.DashButtons,
                value => Settings.Gamepad.DashButtons = value);
        }

        protected override void PushImpl()
        {
            _stick.value = Settings.Gamepad.MotionStick.ToString();
            _responseCurve.SetValueWithoutNotify(Settings.Gamepad.ResponseCurve);
        }
    }
}
