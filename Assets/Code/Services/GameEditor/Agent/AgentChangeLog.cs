using System.Collections.Generic;
using BH.SDK.Agent.Messages;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> A bounded log of what changed and who changed it, oldest entry first. Pure, so the
    /// ring rules are testable without an editor. </summary>
    public sealed class AgentChangeLog
    {
        private readonly int _capacity;
        private readonly Queue<AgentChange> _entries;

        // The newest revision the ring has forgotten: a caller that saw that much lost nothing.
        private int _forgottenUpTo;

        public AgentChangeLog(int capacity)
        {
            _capacity = capacity < 1 ? 1 : capacity;
            _entries = new Queue<AgentChange>(_capacity);
        }

        public int Count => _entries.Count;

        /// <summary> Appends one entry, forgetting the oldest when the ring is full. </summary>
        public void Record(int revision, string source, string nameKey, string caption, bool undo = false)
        {
            if (_entries.Count >= _capacity) _forgottenUpTo = _entries.Dequeue().Revision;

            _entries.Enqueue(new AgentChange
            {
                Revision = revision,
                Source = source,
                NameKey = nameKey,
                Caption = caption,
                Undo = undo,
            });
        }

        /// <summary> Drops every entry: a new level starts its own story at <paramref name="revision"/>.
        /// </summary>
        public void Reset(int revision)
        {
            _entries.Clear();
            _forgottenUpTo = revision;
        }

        /// <summary> Entries newer than <paramref name="revision"/>, oldest first. Truncated is true
        /// when the ring no longer reaches back that far. </summary>
        public List<AgentChange> Since(int revision, out bool truncated)
        {
            truncated = revision < _forgottenUpTo;
            var result = new List<AgentChange>();
            foreach (var entry in _entries)
                if (entry.Revision > revision)
                    result.Add(entry);
            return result;
        }
    }
}
