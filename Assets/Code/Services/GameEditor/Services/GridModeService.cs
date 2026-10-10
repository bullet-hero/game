using System;
using BH.Services.Shared;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // Session state like GizmosModeService: whether the lines are on screen is the current VIEW; cell size
    // and the start state are preferences (GameEditorSettings.Grid). The start state is read ONCE, never
    // polled, or a Settings change would undo the author's toggle.

    /// <summary>
    /// Whether the viewport grid is drawn: read by GridOverlayService, and by GizmosInputService for what a
    /// drag snaps onto.
    /// </summary>
    public class GridModeService : IDisposable
    {
        private readonly Subject<bool> _onChanged = new();

        public bool Enabled { get; private set; }

        public GridModeService(GameData gameData)
        {
            Enabled = gameData.Settings.GameEditor.Grid.ActiveDefault;
        }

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
