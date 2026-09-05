using System;
using System.Collections.Generic;
using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// IValueView&lt;IString&gt; - Value (single text field) / Localized. Unlike FloatValueView/
    /// Vector2ValueView/Color4ValueView/Color3ValueView, Localized isn't edited inline (its list of language/text
    /// pairs is unbounded) - it only shows a summary and a button, and EditLocalizedRequested is
    /// the owner's cue to open an actual modal editor (StringLocalizedEditorView, Services.GameEditor)
    /// and feed edited results back through Bind. Also unlike the other Value views, this one
    /// doesn't own/clone its own VisualTreeAsset template - it's used in exactly one place
    /// (InspectorTextView's Text foldout), so it just queries pre-existing named elements off the
    /// shared root, the same way BaseInspectorObjectView's own views do.
    /// </summary>
    public class StringValueView : IValueView<IString>, IMixedAware
    {
        // The variants this field OFFERS, in the order the dropdown lists them - the
        // wrapper indexes this array, so it is what the value is read back out of.
        private static readonly StringType[] TypeValues =
        {
            StringType.Value, StringType.Localized,
        };

        private readonly DropdownField _type;
        private readonly LocalizedEnumDropdown<StringType> _typeChoices;
        private readonly TextField _valueSingle;
        private readonly VisualElement _panelLocalized;
        private readonly Label _localizedSummary;
        private readonly Button _localizedEdit;
        private readonly ILocalizedText _text;

        private readonly CompositeDisposable _disposables = new(4);
        private readonly Subject<IString> _valueChanged = new();
        private readonly Subject<Unit> _editLocalizedRequested = new();
        public IObservable<IString> ValueChanged => _valueChanged;

        /// <summary> Fires when the user clicks "Edit Localized Text..." - the owner opens the actual modal editor and pushes results back through Bind/Execute; this view never opens it itself (Composites is Operation/DI-agnostic, see IValueView). </summary>
        public IObservable<Unit> EditLocalizedRequested => _editLocalizedRequested;

        private StringType _currentType;
        private IString _current;

        public bool IsBind { get; private set; }

        public StringValueView(VisualElement root, ILocalizedText text)
        {
            _type = root.Q<DropdownField>("inspector-text-type");
            _valueSingle = root.Q<TextField>("inspector-text-single");
            _panelLocalized = root.Q<VisualElement>("inspector-text-localized-panel");
            _localizedSummary = root.Q<Label>("inspector-text-localized-summary");
            _localizedEdit = root.Q<Button>("inspector-text-localized-edit");
            _text = text;

            _typeChoices = new LocalizedEnumDropdown<StringType>(_type, text, TypeValues);
            _valueSingle.isDelayed = true;

            _valueSingle.SubscribeCallbackValue(OnFieldChanged).AddTo(_disposables);
            _typeChoices.Register().AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
            _localizedEdit.SubscribeCallback<ClickEvent>(OnEditLocalizedClicked).AddTo(_disposables);
        }

        public void Bind(IString value)
        {
            IsBind = true;
            Refresh(value);
        }

        public void Unbind()
        {
            IsBind = false;
            SetMixed(ValueMixedMask.None);
        }

        // X is the text itself. There is no per-language mixed reading for the Localized variant -
        // its editor is a modal over an unbounded list, and a summary line saying "two selections
        // disagree" is as much as this row can honestly say.
        public void SetMixed(ValueMixedMask mask)
        {
            var mixed = mask != ValueMixedMask.None;
            MixedValueUI.Set(_type, mask.HasFlag(ValueMixedMask.Type));
            MixedValueUI.Set(_valueSingle, mask.HasFlag(ValueMixedMask.X));
            if (mixed) _localizedSummary.text = MixedValueUI.Dash;
        }

        /// <summary> Convenience for callers with a single "do they agree" answer. </summary>
        public void SetMixed(bool mixed)
            => SetMixed(mixed ? ValueMixedMask.Type | ValueMixedMask.X : ValueMixedMask.None);

        private void Refresh(IString value)
        {
            _current = value;
            _currentType = value.GetModelType();
            _typeChoices.SetValueWithoutNotify(_currentType);
            UpdatePanels();

            switch (_currentType)
            {
                case StringType.Value:
                    _valueSingle.SetValueWithoutNotify(((StringValue)value).Value);
                    break;
                case StringType.Localized:
                    _localizedSummary.text = BuildSummary((StringLocalized)value);
                    break;
            }
        }

        private void UpdatePanels()
        {
            _valueSingle.style.display = _currentType == StringType.Value ? DisplayStyle.Flex : DisplayStyle.None;
            _panelLocalized.style.display =
                _currentType == StringType.Localized ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private string BuildSummary(StringLocalized localized)
        {
            if (localized.Strings.Count == 0) return _text.Get("editor_inspector-text-localized_summary");

            var codes = string.Join(", ", localized.Strings.ConvertAll(entry
                => string.IsNullOrEmpty(entry.LanguageCode) ? "?" : entry.LanguageCode));
            return _text.Get("editor_inspector-text-localized_languages", localized.Strings.Count, codes);
        }

        // Switching variant carries the current text over as a seed (Value="Hello" -> Localized
        // gets one DefaultLanguageCode entry with that same text, and back), mirroring
        // FloatValueView's dropdown-switch behaviour, so the author doesn't lose their text.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = _typeChoices.Value.Value;
            if (newType == _currentType) return;
            if (newType == _currentType) return;

            var seed = _currentType == StringType.Localized
                ? FirstValueOrEmpty((StringLocalized)_current)
                : _valueSingle.value;
            IString newValue = newType switch
            {
                StringType.Value => new StringValue(seed),
                StringType.Localized => new StringLocalized(new StringLanguage(ValueRules.DefaultLanguageCode, seed)),
                _ => new StringValue(seed),
            };

            Refresh(newValue);
            _valueChanged.OnNext(newValue);
        }

        private static string FirstValueOrEmpty(StringLocalized localized)
            => localized.Strings.Count > 0 ? localized.Strings[0].Value : string.Empty;

        private void OnFieldChanged(ChangeEvent<string> evt)
        {
            if (!IsBind || _currentType != StringType.Value) return;
            IString value = new StringValue(_valueSingle.value);
            _valueChanged.OnNext(value);
        }

        private void OnEditLocalizedClicked(ClickEvent evt)
        {
            if (!IsBind) return;
            _editLocalizedRequested.OnNext(Unit.Default);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _typeChoices.Dispose();
            _valueChanged.Dispose();
            _editLocalizedRequested.Dispose();
        }
    }
}