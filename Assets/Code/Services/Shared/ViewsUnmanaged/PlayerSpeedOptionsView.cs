using System.Globalization;
using BH.Shared.Utils;
using SimpleUITK;
using SimpleUITK.Extensions;
using UnityEngine.UIElements;

namespace BH.Services.Shared.ViewsUnmanaged
{
    public class PlayerSpeedOptionsView : View
    {
        private readonly Label _speedText;
        private readonly ToggleButtonGroup _speedOptions;
        private readonly Slider _speedSlider;

        public float Speed { get; private set; }
        
        public PlayerSpeedOptionsView(float initialSpeed, VisualElement root) : base(root)
        {
            _speedText = root.Q<Label>("speed-text");
            _speedOptions = root.Q<ToggleButtonGroup>("speed-options");
            _speedSlider = root.Q<Slider>("speed-slider");
            
            Speed = initialSpeed;
            UpdateOptionsNoCallback();
            UpdateSliderNoCallback();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _speedOptions.RegisterValueChangedCallback(OptionsChanged);
            _speedSlider.RegisterValueChangedCallback(SliderChanged);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _speedOptions.UnregisterValueChangedCallback(OptionsChanged);
            _speedSlider.UnregisterValueChangedCallback(SliderChanged);
        }
        
        public void SetValueWithoutNotify(float value)
        {
            Speed = value;
            
            UpdateOptionsNoCallback();
            UpdateSliderNoCallback();
        }
        private void OptionsChanged(ChangeEvent<ToggleButtonGroupState> e)
        {
            if (e.newValue[0]) Speed = 0.5f;
            else if (e.newValue[1]) Speed = 1.0f;
            else if (e.newValue[2]) Speed = 2.0f;
            // The 4th button is the "custom" bucket, so its value only has to be none of the three
            // presets above - it must stay inside FrameRules' own range, which no longer reaches 3.
            else Speed = 1.5f;

            UpdateSliderNoCallback();
        }
        private void SliderChanged(ChangeEvent<float> e)
        {
            // Same quantize-then-clamp path the editor's own speed control uses (SpeedLabelField),
            // so a speed picked here can never be one the editor would refuse to display.
            Speed = FrameUtils.FormatSpeed(_speedSlider.value);

            UpdateOptionsNoCallback();
            UpdateSliderTextNoCallback();
        }

        private void UpdateOptionsNoCallback()
        {
            const int optionsCount = 4;
            switch (Speed)
            {
                case 0.5f:
                    _speedOptions.SetSingleValueWithoutNotify(0, optionsCount);
                    break;
                case 1.0f:
                    _speedOptions.SetSingleValueWithoutNotify(1, optionsCount);
                    break;
                case 2.0f:
                    _speedOptions.SetSingleValueWithoutNotify(2, optionsCount);
                    break;
                default:
                    _speedOptions.SetSingleValueWithoutNotify(3, optionsCount);
                    break;
            }
        }
        private void UpdateSliderNoCallback()
        {
            _speedSlider.SetValueWithoutNotify(Speed);
            UpdateSliderTextNoCallback();
        }
        private void UpdateSliderTextNoCallback()
        {
            _speedSlider.label = Speed.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}