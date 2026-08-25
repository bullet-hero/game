using System;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // Session state, exactly like GizmosModeService's own - and for the same reason: whether the
    // lines are on screen right now is the current VIEW, not a preference. What IS a preference is
    // how big a cell is, which is why that half lives in GameEditorSettings.Grid.Size and this one
    // does not: a level authored on a half-unit grid stays authored on one across sessions, while a
    // grid switched on to line two objects up is done with the moment they are lined up.

    /// <summary>
    /// Whether the editor's viewport grid is currently drawn. <see cref="GridOverlayService"/> reads
    /// it to decide what to draw, <see cref="GizmosInputService"/> to decide what a position drag
    /// snaps onto.
    /// </summary>
    public class GridModeService : IDisposable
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
