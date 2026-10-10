using System;
using System.Globalization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // Common answers, one press each, beside a field that still takes any number. Owns no value (a chip
    // writes the field); lit only while the field holds exactly its number. Refresh copies the field's
    // enabled state.

    /// <summary> A row of preset numbers for an IntegerField. </summary>
    public sealed class ValueChips : IDisposable
    {
        public const string UssClassName = "value-chips";
        public const string ChipUssClassName = "value-chips__chip";

        private readonly IntegerField _field;
        private readonly int[] _values;
        private readonly Button[] _chips;
        private readonly CompositeDisposable _disposables = new();

        /// <summary> The chip row, for the owner to place. </summary>
        public VisualElement Root { get; }

        public ValueChips(IntegerField field, params int[] values)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
            _values = values ?? Array.Empty<int>();

            Root = new VisualElement();
            Root.AddToClassList(UssClassName);

            _chips = new Button[_values.Length];
            for (var i = 0; i < _values.Length; i++)
            {
                var value = _values[i];
                var chip = new Button { text = value.ToString(CultureInfo.InvariantCulture), focusable = true };
                chip.AddToClassList("btn-check1");
                chip.AddToClassList(ChipUssClassName);
                chip.SubscribeCallback<ClickEvent>(_ => _field.value = value).AddTo(_disposables);

                _chips[i] = chip;
                Root.Add(chip);
            }

            _field.SubscribeCallbackValue<int>(_ => Refresh()).AddTo(_disposables);
            Refresh();
        }

        /// <summary> Lights the chip equal to the field's value and follows the field's own enabled
        /// state. Call after a silent push and after anything that gates the field. </summary>
        public void Refresh()
        {
            Root.SetEnabled(_field.enabledSelf);
            for (var i = 0; i < _chips.Length; i++)
                _chips[i].SetCheckedPseudoState(_field.value == _values[i]);
        }

        public void Dispose() => _disposables.Dispose();
    }
}
