using System;
using BH.Services.GameEditor.Models;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Which viewport gizmo is active (seven, exclusive) and whether snapping is on (independent, default
    /// on). GizmosOverlayService draws from ActiveMode; GizmosInputService reads both to intercept and snap.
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
