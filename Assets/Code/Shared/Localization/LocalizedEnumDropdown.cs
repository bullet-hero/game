using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Shared.Localization
{
    // Choices are written from keys and the value is read back by INDEX, which no translation can move
    // (Enum.Parse of localized text throws). The choice list is rebuilt on a language change, because a
    // DropdownField owns its strings by value. A subset constructor argument indexes the offered list.

    /// <summary> A DropdownField over an enum, with localized choices and a value read by index. </summary>
    public class LocalizedEnumDropdown<TEnum> : IDisposable where TEnum : struct, Enum
    {
        private readonly DropdownField _field;
        private readonly ILocalizedText _text;
        private readonly TEnum[] _values;

        private readonly SilentReactiveProperty _value = new();
        private IDisposable _languageSubscription;
        private bool _registered;

        /// <summary> The selected value. Writing it moves the dropdown; the dropdown moving writes
        /// it. </summary>
        public IReadOnlyReactiveProperty<TEnum> Value => _value;

        public LocalizedEnumDropdown(DropdownField field, ILocalizedText text, IReadOnlyList<TEnum> values = null)
        {
            _field = field;
            _text = text;
            _values = ToArray(values);
        }

        /// <summary> Fills the choices, starts following the language and reports changes until the
        /// returned handle is disposed. </summary>
        public IDisposable Register()
        {
            if (_registered) return Disposable.Create(Unregister);

            _registered = true;
            RebuildChoices();

            _field.RegisterValueChangedCallback(OnFieldChanged);
            _languageSubscription = _text.LanguageChanged.Subscribe(_ => RebuildChoices());
            return Disposable.Create(Unregister);
        }

        public void Unregister()
        {
            if (!_registered) return;

            _registered = false;
            _field.UnregisterValueChangedCallback(OnFieldChanged);
            _languageSubscription?.Dispose();
            _languageSubscription = null;
        }

        // `_value.Value =` raises on every distinct write (UniRx has no silent setter), so SetValue is
        // the protected route; a late subscriber still gets the current value on Subscribe.
        // Why Push must not notify: Docs/Issues/LOCALIZATION_HISTORY.md

        /// <summary> Moves the dropdown without reporting a change - for pushing model state in.
        /// Neither the field's callbacks nor <see cref="Value"/>'s subscribers hear it. </summary>
        public void SetValueWithoutNotify(TEnum value)
        {
            var index = IndexOf(value);
            if (index < 0) return;

            _value.SetWithoutNotify(value);
            _field.SetValueWithoutNotify(_field.choices.Count > index ? _field.choices[index] : null);
            _field.index = index;
        }

        public void Dispose()
        {
            Unregister();
            _value.Dispose();
        }

        private sealed class SilentReactiveProperty : ReactiveProperty<TEnum>
        {
            public void SetWithoutNotify(TEnum value) => SetValue(value);
        }

        private void RebuildChoices()
        {
            var index = _field.index;
            var choices = new List<string>(_values.Length);
            foreach (var value in _values)
                choices.Add(_text.GetOr(EnumKeys.Key(value), value.ToString()));

            _field.choices = choices;

            // Restoring by index rather than by value keeps a selection the author made before the
            // language moved: the same row stays picked even though every string under it changed.
            if (index >= 0 && index < choices.Count) _field.index = index;
        }

        private void OnFieldChanged(ChangeEvent<string> evt)
        {
            var index = _field.index;
            if (index < 0 || index >= _values.Length) return;

            _value.Value = _values[index];
        }

        private int IndexOf(TEnum value)
        {
            for (var i = 0; i < _values.Length; i++)
                if (EqualityComparer<TEnum>.Default.Equals(_values[i], value))
                    return i;
            return -1;
        }

        private static TEnum[] ToArray(IReadOnlyList<TEnum> values)
        {
            if (values == null) return (TEnum[])Enum.GetValues(typeof(TEnum));

            var copy = new TEnum[values.Count];
            for (var i = 0; i < values.Count; i++) copy[i] = values[i];
            return copy;
        }
    }
}
