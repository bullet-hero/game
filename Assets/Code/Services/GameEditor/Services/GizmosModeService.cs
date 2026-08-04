using System;
using BH.Services.GameEditor.Models;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Single source of truth for which viewport gizmo is active (the 7 mutually-exclusive
    /// "gizmos-*" toolbar buttons, wired in EditorView) and whether snapping ("gizmos-magnet",
    /// independent toggle, active by default) is currently on. GizmosOverlayService reads
    /// ActiveMode to decide what to draw; GizmosInputService reads both to decide whether to
    /// intercept a pointer-down and whether to snap a drag delta.
    /// </summary>
    public class GizmosModeService : IDisposable
    {
        private readonly Subject<GizmosMode> _onModeChanged = new();
        private readonly Subject<bool> _onSnapChanged = new();

        public GizmosMode ActiveMode { get; private set; } = GizmosMode.None;
        public bool SnapEnabled { get; private set; } = true;

        public IObservable<GizmosMode> OnModeChanged => _onModeChanged;
        public IObservable<bool> OnSnapChanged => _onSnapChanged;

        public void SetMode(GizmosMode mode)
        {
            if (ActiveMode == mode) return;
            ActiveMode = mode;
            _onModeChanged.OnNext(mode);
        }

        public void ToggleSnap()
        {
            SnapEnabled = !SnapEnabled;
            _onSnapChanged.OnNext(SnapEnabled);
        }

        public void Dispose()
        {
            _onModeChanged.Dispose();
            _onSnapChanged.Dispose();
        }
    }
}
