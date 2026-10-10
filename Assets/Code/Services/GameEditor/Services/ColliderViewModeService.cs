using System;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // Session state like GridModeService: whether every hitbox is drawn NOW is the current view, not a
    // preference. Separate from SelectionColliderOverlayService: "what does THIS hit" versus "what hits
    // anything at all".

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
