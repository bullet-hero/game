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
    /// A gamepad: which stick steers, how its deflection is shaped, and which buttons dash.
    /// </summary>
    public class ControlsGamepadView : BaseControlsDevicePanelView
    {
        private readonly DropdownField _stick;
        private readonly Slider _responseCurve;
        private readonly VisualElement _dashButtons;

        private LocalizedEnumDropdown<MotionStick> _stickChoices;

        public override ControlDevice Device => ControlDevice.Gamepad;

        public ControlsGamepadView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _stick = Root.Q<DropdownField>("controls-pad-stick");
            _responseCurve = Root.Q<Slider>("controls-pad-response-curve");
            _dashButtons = Root.Q<VisualElement>("controls-gamepad-dash-buttons");
        }

        protected override void RegisterImpl()
        {
            _stickChoices = LocalizedDropdown<MotionStick>(_stick,
                value => Settings.Gamepad.MotionStick = value);
            _responseCurve.SubscribeCallbackValue(_ => Write(() =>
                Settings.Gamepad.ResponseCurve = _responseCurve.value)).AddTo(Disposables);

            BuildMask(_dashButtons, () => Settings.Gamepad.DashButtons,
                value => Settings.Gamepad.DashButtons = value);
        }

        protected override void PushImpl()
        {
            _stickChoices.SetValueWithoutNotify(Settings.Gamepad.MotionStick);
            _responseCurve.SetValueWithoutNotify(Settings.Gamepad.ResponseCurve);
        }
    }
}
