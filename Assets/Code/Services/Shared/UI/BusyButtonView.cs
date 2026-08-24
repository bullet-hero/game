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

    /// <summary> Disables a button and lays a turning spinner over it while a write is running. </summary>
    public class BusyButtonView
    {
        private readonly BusyGateService _busy;
        private readonly Button _button;
        private readonly VisualElement _spinner;
        private readonly Func<bool> _available;

        // TWO THINGS DECIDE WHETHER THE BUTTON IS ENABLED, and before `available` existed only one of
        // them could be written down. A screen whose button is conditionally usable at all - Package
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
            _spinner.style.display = DisplayStyle.None;
        }

        /// <summary> Starts following the busy slot; dispose the handle to stop and restore the button. </summary>
        public IDisposable Register()
        {
            _button.Add(_spinner);

            var subscription = _busy.Changed.Subscribe(Apply);
            var spinner = _busy.RegisterSpinner(_spinner);

            Apply(_busy.IsBusy);

            return Disposable.Create(() =>
            {
                subscription.Dispose();
                spinner.Dispose();

                // Restored rather than left as it was found: the wrapper is what disabled the button,
                // so a screen torn down mid-save must not hand the next one a dead button.
                Apply(false);
                _spinner.RemoveFromHierarchy();
            });
        }

        /// <summary> Re-applies the current busy state - call when what `available` answers changed. </summary>
        public void Refresh() => Apply(_busy.IsBusy);

        private void Apply(bool busy)
        {
            _button.SetEnabled(!busy && (_available == null || _available()));
            _spinner.style.display = busy ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}