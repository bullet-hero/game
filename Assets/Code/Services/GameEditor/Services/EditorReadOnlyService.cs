using System;
using BH.GameEditor;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // THE EDITOR STAYS INTERACTIVE, IT JUST STOPS ACCEPTING EDITS. A history jump replays operations
    // across frames so the author can watch the level change, which rules out both of the obvious
    // alternatives: a full-screen loading panel hides the very thing being watched, and freezing the
    // main thread for the whole replay shows nothing at all. What is taken away is authorship for the
    // duration - the viewport still pans, the playhead still scrubs, playback still runs.
    //
    // The hard half is `LevelEditor.IsLocked`, set from here: every write to a level goes through
    // Execute/Undo/Redo, so one flag covers keybindings, the command palette and a gizmo drag
    // committing on release alike. Greying panels is only the affordance - see EditorView.
    //
    // Sessions nest by COUNTING for LoadingScreenService's reason: one author-visible "the editor is
    // busy" can be several overlapping reasons in code, and replacing rather than counting would
    // unlock at the first inner exit.

    /// <summary> The editor's read-only mode: everything still moves, nothing may be edited. </summary>
    public class EditorReadOnlyService : IDisposable
    {
        private readonly LevelEditor _editor;

        private readonly Subject<bool> _changed = new();

        private int _depth;
        private bool _disposed;

        /// <summary> True while at least one session is open. </summary>
        public bool IsReadOnly => _depth > 0;

        /// <summary> Fires on every transition, never twice on the same value. </summary>
        public IObservable<bool> Changed => _changed;

        public EditorReadOnlyService(LevelEditor editor)
        {
            _editor = editor;
        }

        /// <summary> Opens a session. Dispose the handle to close it - a `using` is the intended
        /// shape. </summary>
        public IDisposable Enter()
        {
            _depth++;
            if (_depth == 1) Apply(true);
            return new Session(this);
        }

        // Restored rather than left as found, the same call BusyButtonView's own teardown makes: this
        // service is what locked the editor, so a scope torn down mid-jump must not hand the next
        // screen a LevelEditor that refuses every edit forever.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _depth = 0;
            _editor.IsLocked = false;
            _changed.Dispose();
        }

        private void Release()
        {
            if (_disposed || _depth == 0) return;

            _depth--;
            if (_depth == 0) Apply(false);
        }

        private void Apply(bool readOnly)
        {
            _editor.IsLocked = readOnly;
            _changed.OnNext(readOnly);
        }

        private sealed class Session : IDisposable
        {
            private EditorReadOnlyService _owner;

            public Session(EditorReadOnlyService owner) => _owner = owner;

            public void Dispose()
            {
                if (_owner == null) return;

                _owner.Release();
                _owner = null;
            }
        }
    }
}
