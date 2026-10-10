using System;
using BH.GameEditor;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // The editor stays interactive but stops accepting EDITS: the hard half is LevelEditor.IsLocked, set from
    // here (every write goes through Execute/Undo/Redo); greying panels is only the affordance. Sessions nest
    // by COUNTING, not replacing.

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
