using System;
using BH.Services.Shared.Progress;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // The VISIBLE half of the single busy slot; `BusyGateService` is the half that actually refuses a
    // second write. A wrapper here can only ever be an affordance - `ShortcutId.EditorSave` (Ctrl+S)
    // and the editor's command palette both reach `EditorService` without going near a button - so
    // nothing may rely on this to keep two saves from overlapping.
    //
    // The spinner is CREATED HERE rather than authored into each button's `.uxml`. Nine buttons across
    // four screens carry one, several of them out of shared templates, and every one of those files
    // would have had to grow the same element with the same name. The look lives in `Style.uss` as
    // `.busy-spinner`; this only adds the element, and `BusyGateService`'s tick turns it, so every
    // spinner on screen sits at the same angle instead of drifting apart.
    //
    // A BUTTON MEASURES ITS OWN TEXT ONLY WHILE IT IS A LEAF, and that is why the spinner is parented
    // for the length of the write and not for the length of the screen. A `Button` is a `TextElement`:
    // its intrinsic size comes from a measure function the layout engine consults on childless nodes
    // alone, so the moment ANYTHING is parented into it the button is sized from its children instead
    // - and `position: absolute` does not exempt an overlay from being one. The spinner was added in
    // `Register` and merely hidden with `display`, which meant every wrapped button on every screen
    // spent its whole life collapsed to its own padding and border, its label overflowing a box half
    // the height of the identical unwrapped button beside it. It looked like a stylesheet problem and
    // was reported as one; it was this line.
    //
    // The box is PINNED while the spinner is up, for the same reason: the button really does lose its
    // intrinsic size for that moment, and a Save that shrank its own button - and shifted every row
    // under it - for the length of the write would be the same defect made periodic. The numbers come
    // from the layout the button was already at, so nothing moves. A button not yet laid out has no
    // rect to pin and is left alone; it is about to be measured for the first time anyway.

    /// <summary> Disables a button and lays a turning spinner over it while a write is running. </summary>
    public class BusyButtonView
    {
        private readonly BusyGateService _busy;
        private readonly Button _button;
        private readonly VisualElement _spinner;
        private readonly Func<bool> _available;

        private bool _covered;
        private bool _pinned;

        // TWO THINGS DECIDE WHETHER THE BUTTON IS ENABLED, and before `available` existed only one of
        // them could be written down. A screen whose button is conditionally usable at all - Archive
        // Export and Afterbeat Export are disabled off-platform, Create Level is disabled with no
        // preset - used to call `SetEnabled` itself, and the two writers overwrote each other in both
        // directions: a refresh during a write re-enabled a greyed button, and the release at the end
        // of the write enabled one that was never usable here. Handing the availability question over
        // makes this the only writer, and `Refresh` is how the owner says its answer changed.
        //
        // `available` is asked on every apply rather than stored as a bool, so the owner keeps its
        // own condition where it already lives; null means "always usable", which is what every
        // existing caller wants and gets without saying so.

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
