using System;
using BH.Services.Shared.Progress;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // Only an affordance: BusyGateService refuses the second write (Ctrl+S reaches EditorService buttonless).
    // TRAP: a Button measures its text only while a LEAF, so the spinner is parented for the write alone and
    // the box is pinned meanwhile. Why, and the rest: Docs/Architecture/SHARED_UI.md

    /// <summary> Disables a button and lays a turning spinner over it while a write is running. </summary>
    public class BusyButtonView
    {
        private readonly BusyGateService _busy;
        private readonly Button _button;
        private readonly VisualElement _spinner;
        private readonly Func<bool> _available;

        private bool _covered;
        private bool _pinned;

        // `available` is asked on every apply, never stored; null = always usable. This is the ONLY writer of
        // enabled: a screen calling SetEnabled itself overwrote it in both directions. Refresh = answer
        // changed.

        public BusyButtonView(BusyGateService busy, Button button, Func<bool> available = null)
        {
            _busy = busy;
            _button = button;
            _available = available;

            _spinner = new VisualElement { name = "busy-spinner", pickingMode = PickingMode.Ignore };
            _spinner.AddToClassList("busy-spinner");
        }

        /// <summary> Starts following the busy slot; dispose the handle to stop and restore the button. </summary>
        public IDisposable Register()
        {
            var subscription = _busy.Changed.Subscribe(Apply);
            var spinner = _busy.RegisterSpinner(_spinner);

            Apply(_busy.IsBusy);

            return Disposable.Create(() =>
            {
                subscription.Dispose();
                spinner.Dispose();

                // Restored rather than left as it was found: the wrapper is what disabled the button
                // and what took its box, so a screen torn down mid-save must not hand the next one a
                // dead button frozen at the size this one happened to draw it.
                Apply(false);
            });
        }

        /// <summary> Re-applies the current busy state - call when what `available` answers changed. </summary>
        public void Refresh() => Apply(_busy.IsBusy);

        private void Apply(bool busy)
        {
            _button.SetEnabled(!busy && (_available == null || _available()));
            Cover(busy);
        }

        private void Cover(bool covered)
        {
            if (covered == _covered) return;
            _covered = covered;

            if (covered)
            {
                PinBox();
                _button.Add(_spinner);
            }
            else
            {
                _spinner.RemoveFromHierarchy();
                ReleaseBox();
            }
        }

        private void PinBox()
        {
            var rect = _button.layout;
            if (float.IsNaN(rect.width) || float.IsNaN(rect.height) || rect.width <= 0f || rect.height <= 0f)
                return;

            // UI Toolkit sizes with the border box, which is what `layout` is - so these hold the
            // button at exactly the size it is being drawn at, not at a content box plus guesswork.
            _button.style.minWidth = rect.width;
            _button.style.minHeight = rect.height;
            _pinned = true;
        }

        private void ReleaseBox()
        {
            if (!_pinned) return;
            _pinned = false;

            // `Null`, not the numbers this found: whatever `Style.uss` or the screen's own sheet says
            // about this button's minimum has to come back, and an inline value would outrank it.
            _button.style.minWidth = StyleKeyword.Null;
            _button.style.minHeight = StyleKeyword.Null;
        }
    }
}
