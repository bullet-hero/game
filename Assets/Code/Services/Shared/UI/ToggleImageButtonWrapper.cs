using System;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    public class ToggleImageButtonWrapper
    {
        private readonly Button _button;
        private readonly StyleBackground _enable;
        private readonly StyleBackground _disable;
        
        public readonly ReactiveProperty<bool> Value = new();
        private IDisposable _disposable;

        public ToggleImageButtonWrapper(Button button, VectorImage enable, VectorImage disable)
        {
            _button = button;
            _enable = new StyleBackground(Background.FromVectorImage(enable));
            _disable = new StyleBackground(Background.FromVectorImage(disable));
        }

        public IDisposable Register()
        {
            _button.RegisterCallback<ClickEvent>(OnButtonClicked);
            
            _disposable = Value.Subscribe(SetValue);
            return Disposable.Create(Unregister);
        }
        public void Unregister()
        {
            _button.UnregisterCallback<ClickEvent>(OnButtonClicked);
            _disposable.Dispose();
        }

        private void SetValue(bool value)
        {
            _button.SetCheckedPseudoState(value);
            _button.style.backgroundImage = value ? _enable : _disable;
        }
        private void OnButtonClicked(ClickEvent evt)
        {
            Value.Value = !Value.Value;
        }
    }
}