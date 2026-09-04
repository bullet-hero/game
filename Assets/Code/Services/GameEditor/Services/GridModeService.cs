using System;
using BH.Services.Shared;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // Session state, exactly like GizmosModeService's own - and for the same reason: whether the
    // lines are on screen right now is the current VIEW, not a preference. What IS a preference is
    // how big a cell is and where the session STARTS, which is why those live in
    // GameEditorSettings.Grid and this does not: a level authored on a half-unit grid stays authored
    // on one across sessions, while a grid switched off to look at something is on again the moment
    // the author wants it back.
    //
    // The starting state is read ONCE, here, and never polled - which is what makes it a starting
    // state rather than a second switch: changing it in Settings with the editor open would
    // otherwise reach over and undo whatever the author had just toggled. Same shape as the preview
    // player's, whose ActiveDefault reaches SetActive once at creation (EditorAvatarService).
    // Setting the property directly rather than through SetEnabled is deliberate too: this runs
    // before anything can have subscribed, and an event nobody is listening to is not a state
    // change anyone can act on - EditorView reads Enabled when it builds its button.

    /// <summary>
    /// Whether the editor's viewport grid is currently drawn. <see cref="GridOverlayService"/> reads
    /// it to decide what to draw, <see cref="GizmosInputService"/> to decide what a position drag
    /// snaps onto.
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
