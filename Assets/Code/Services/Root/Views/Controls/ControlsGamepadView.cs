using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.UI;
using BH.Shared.Localization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// A gamepad: which stick steers and how its deflection is shaped. Its buttons are not a setting -
    /// every one but Start and Select dashes, and Start pauses; the panel says so in a line of text.
    /// </summary>
    public class ControlsGamepadView : BaseControlsDevicePanelView
    {
        private readonly DropdownField _stick;
        private readonly Slider _responseCurve;

        private readonly SegmentedDropdown _stickSegments;
        private LocalizedEnumDropdown<MotionStick> _stickChoices;

        public override ControlDevice Device => ControlDevice.Gamepad;

        protected override float PreviewCurve => Settings.Gamepad.ResponseCurve;

        public ControlsGamepadView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _stick = Root.Q<DropdownField>("controls-pad-stick");
            _responseCurve = Root.Q<Slider>("controls-pad-response-curve");
            _stickSegments = new SegmentedDropdown(_stick);
        }

        protected override void RegisterOwn()
        {
            _stickChoices = LocalizedDropdown<MotionStick>(_stick,
                value => Settings.Gamepad.MotionStick = value);
            _responseCurve.SubscribeCallbackValue(_ => Write(() =>
                Settings.Gamepad.ResponseCurve = _responseCurve.value)).AddTo(Disposables);
            _responseCurve.SubscribeCallbackValue(_ => PushCurvePreview()).AddTo(Disposables);
            _stickSegments.AddTo(Disposables);
        }

        protected override void PushOwn()
        {
            _stickChoices.SetValueWithoutNotify(Settings.Gamepad.MotionStick);
            _responseCurve.SetValueWithoutNotify(Settings.Gamepad.ResponseCurve);
            _stickSegments.Refresh();
        }
    }
}