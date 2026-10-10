using System;
using System.Collections.Generic;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Elements
{
    // ONE TOGGLE PER DECLARED BIT, built from the enum. NOT a [UxmlElement] (generic): a host fills a plain
    // empty container. It never saves, resets a session or guards its own pushes; the Controls panels keep
    // those (BaseControlsPanelView.Write), or it would grow a flag per caller.

    /// <summary> A flags enum as a column of toggles, optionally over a binary readout. </summary>
    public sealed class EnumMaskEditor<TFlags> : IDisposable where TFlags : struct, Enum
    {
        private readonly Func<TFlags> _read;
        private readonly List<Entry> _entries = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly Label _readout;

        /// <param name="label"> What one bit is called. <c>MaskBits.Humanize</c> for a mask whose
        /// members are hardware labels, a table lookup for one a player reads as prose. </param>
        /// <param name="binaryReadout"> A "10101" line under the toggles. Off for a mask read as a
        /// list of names, where a bit string says nothing. </param>
        public EnumMaskEditor(VisualElement container, Func<TFlags> read, Action<TFlags> write,
            Func<TFlags, string> label, bool binaryReadout)
        {
            _read = read;
            if (container == null) return;

            container.Clear();

            foreach (TFlags flag in Enum.GetValues(typeof(TFlags)))
            {
                if (!MaskBits.IsSingleBit(flag)) continue;

                var toggle = new Toggle(label(flag));
                toggle.AddToClassList("toggle1");
                toggle.AddToClassList("mask-toggle");
                container.Add(toggle);

                var captured = flag;
                toggle.SubscribeCallbackValue(_ =>
                {
                    write(toggle.value
                        ? MaskBits.Add(read(), captured)
                        : MaskBits.Remove(read(), captured));

                    PushReadout();
                }).AddTo(_disposables);

                _entries.Add(new Entry(toggle, captured));
            }

            if (!binaryReadout) return;

            _readout = new Label();
            _readout.AddToClassList("text2");
            _readout.AddToClassList("mask-readout");
            container.Add(_readout);

            PushReadout();
        }

        /// <summary> Model to UI. Raises nothing - a push that notified would be read back as an
        /// author's edit, the defect every binder on this screen guards against. </summary>
        public void Refresh()
        {
            var mask = _read();

            for (var i = 0; i < _entries.Count; i++)
                _entries[i].Toggle.SetValueWithoutNotify(MaskBits.Has(mask, _entries[i].Flag));

            PushReadout();
        }

        public void Dispose() => _disposables.Dispose();

        private void PushReadout()
        {
            if (_readout == null) return;

            _readout.text = MaskBits.Format(_read());
        }

        private readonly struct Entry
        {
            public readonly Toggle Toggle;
            public readonly TFlags Flag;

            public Entry(Toggle toggle, TFlags flag)
            {
                Toggle = toggle;
                Flag = flag;
            }
        }
    }
}
