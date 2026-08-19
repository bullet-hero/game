using System;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // Session state, exactly like GridModeService's and GizmosModeService's, and for the same reason:
    // whether every hitbox in the level is drawn right now is the current VIEW, not a preference. The
    // opposite call would leave an author opening a level to a screen full of red fills they switched
    // on days earlier to check one object.
    //
    // Separate from the per-selection overlay (SelectionColliderOverlayService, which needs no toggle
    // at all - it answers a question the author asked by selecting something) because the two are
    // different questions: "what does THIS hit" versus "what hits anything at all".

    /// <summary>
    /// Whether the editor draws every collider in the frame. <see cref="ColliderOverlayService"/>
    /// reads it to decide what to draw.
    /// </summary>
    public class ColliderViewModeService : IDisposable
    {
        private readonly Subject<bool> _onChanged = new();

        public bool Enabled { get; private set; }

        public IObservable<bool> OnChanged => _onChanged;

        public void SetEnabled(bool enabled)
        {
            if (Enabled == enabled) return;
            Enabled = enabled;
            _onChanged.OnNext(enabled);
        }
        public void Toggle() => SetEnabled(!Enabled);

        public void Dispose()
        {
            _onChanged.Dispose();
        }
    }
}
