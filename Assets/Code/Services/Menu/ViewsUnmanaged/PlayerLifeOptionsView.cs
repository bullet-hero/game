using System;
using SimpleUITK;
using SimpleUITK.Extensions;
using UnityEngine.UIElements;

namespace Services.Menu.ViewsUnmanaged
{
    public class PlayerLifeOptionsView : View
    {
        private readonly Label _lifesText;
        private readonly ToggleButtonGroup _lifesOptions;
        private readonly SliderInt _lifesSlider;

        public int LifeCount { get; private set; }
        
        public PlayerLifeOptionsView(int initialLifeCount, VisualElement root) : base(root)
        {
            _lifesText = root.Q<Label>("life-text");
            _lifesOptions = root.Q<ToggleButtonGroup>("life-options");
            _lifesSlider = root.Q<SliderInt>("life-slider");
            
            LifeCount = initialLifeCount;
            UpdateOptionsNoCallback();
            UpdateSliderNoCallback();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _lifesOptions.RegisterValueChangedCallback(LifesOptionsChanged);
            _lifesSlider.RegisterValueChangedCallback(LifesSliderChanged);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _lifesOptions.UnregisterValueChangedCallback(LifesOptionsChanged);
            _lifesSlider.UnregisterValueChangedCallback(LifesSliderChanged);
        }
        
        public void SetValueWithoutNotify(int value)
        {
            LifeCount = value;
            
            UpdateOptionsNoCallback();
            UpdateSliderNoCallback();
        }
        private void LifesOptionsChanged(ChangeEvent<ToggleButtonGroupState> e)
        {
            if (e.newValue[0]) LifeCount = 0;
            else if (e.newValue[1]) LifeCount = 1;
            else if (e.newValue[2]) LifeCount = 3;
            else LifeCount = 5; // some random value
            
            UpdateSliderNoCallback();
        }
        private void LifesSliderChanged(ChangeEvent<int> e)
        {
            LifeCount = _lifesSlider.value;
            
            UpdateOptionsNoCallback();
            UpdateSliderTextNoCallback();
        }

        private void UpdateOptionsNoCallback()
        {
            const int optionsCount = 4;
            switch (LifeCount)
            {
                case 0:
                    _lifesOptions.SetSingleValueWithoutNotify(0, optionsCount);
                    break;
                case 1:
                    _lifesOptions.SetSingleValueWithoutNotify(1, optionsCount);
                    break;
                case 3:
                    _lifesOptions.SetSingleValueWithoutNotify(2, optionsCount);
                    break;
                default:
                    _lifesOptions.SetSingleValueWithoutNotify(3, optionsCount);
                    break;
            }
        }
        private void UpdateSliderNoCallback()
        {
            _lifesSlider.SetValueWithoutNotify(LifeCount);
            UpdateSliderTextNoCallback();
        }
        private void UpdateSliderTextNoCallback()
        {
            _lifesSlider.label = LifeCount.ToString();
        }
    }
}