using System;
using UniRx;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> What the AI is doing right now, for the editor's badge: a caption while one of its writes or
    /// captures runs, nothing otherwise. Nested work keeps the innermost caption until all of it ends.
    /// </summary>
    public sealed class AgentPresence : IDisposable
    {
        private readonly Subject<string> _workChanged = new();

        private int _depth;
        private string _caption;
        private bool _disposed;

        /// <summary> The running work's caption, or null when the AI is idle. </summary>
        public string Caption => _depth > 0 ? _caption : null;

        /// <summary> The new <see cref="Caption"/> whenever work begins, and null when the last of it ends.
        /// </summary>
        public IObservable<string> WorkChanged => _workChanged;

        /// <summary> Marks work as running until the handle is disposed. </summary>
        public IDisposable BeginWork(string caption)
        {
            _depth++;
            _caption = string.IsNullOrWhiteSpace(caption) ? "..." : caption;
            if (!_disposed) _workChanged.OnNext(_caption);
            return new WorkScope(this);
        }

        public void Dispose()
        {
            _disposed = true;
            _workChanged.Dispose();
        }

        private void End()
        {
            if (_depth == 0) return;

            _depth--;
            if (_depth == 0 && !_disposed) _workChanged.OnNext(null);
        }

        private sealed class WorkScope : IDisposable
        {
            private AgentPresence _presence;

            public WorkScope(AgentPresence presence) => _presence = presence;

            public void Dispose()
            {
                _presence?.End();
                _presence = null;
            }
        }
    }
}
