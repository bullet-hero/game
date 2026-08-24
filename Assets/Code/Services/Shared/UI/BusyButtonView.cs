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

        public BusyButtonView(BusyGateService busy, Button button)
        {
            _busy = busy;
            _button = button;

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

        private void Apply(bool busy)
        {
            _button.SetEnabled(!busy);
            _spinner.style.display = busy ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
