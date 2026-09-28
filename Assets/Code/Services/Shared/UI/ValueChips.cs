using System;
using System.Globalization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // THE COMMON ANSWERS, ONE PRESS EACH, beside the field that still takes any number. A frame-rate
    // cap is nearly always one of a handful of refresh rates, and typing "144" into a field on a phone
    // is the slowest way to say it. Like SegmentedDropdown this owns no value: a chip writes the
    // field's `value`, whose own ChangeEvent reaches the binder, and a chip is lit only while the field
    // holds exactly its number - anything else typed by hand lights none, which is the honest reading.
    //
    // A field gated off (a cap that means nothing while vsync is on) takes its chips with it: Refresh
    // copies the field's own enabled state rather than owning a second rule about when it applies.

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
