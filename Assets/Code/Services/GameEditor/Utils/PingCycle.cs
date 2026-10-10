using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Utils
{
    // The walk order is SORTED by raw id (creation order), never the NativeHashSet's enumeration (it changes
    // as the set grows). The cursor survives everything EXCEPT a rebuild: Ping walks, touching the selection
    // restarts it, and the caller rebuilds on the selection's own change channel.

    /// <summary>
    /// The "which one next" half of <see cref="Services.PingSelectionService"/>: a stable order over
    /// a selection plus a cursor into it. Holds no Unity state, so the walk itself is testable.
    /// </summary>
    public class PingCycle
    {
        private readonly List<ObjectId> _order = new(8);
        private int _cursor;

        public int Count => _order.Count;

        /// <summary> Where the next <see cref="TryNext"/> starts looking. </summary>
        public int Cursor => _cursor;

        public IReadOnlyList<ObjectId> Order => _order;

        /// <summary> Replaces the order and sends the cursor back to the front. </summary>
        public void Rebuild(IReadOnlyList<ObjectId> ids)
        {
            _order.Clear();
            for (var i = 0; i < ids.Count; i++)
                _order.Add(ids[i]);
            _order.Sort(CompareIds);
            _cursor = 0;
        }
        public void Clear()
        {
            _order.Clear();
            _cursor = 0;
        }

        // Candidates are SKIPPED, not removed: an object absent from this frame is still selected, and
        // dropping it would renumber the walk per frame change. One scan of the whole order keeps a mostly-
        // invisible selection pinging.

        /// <summary> Advances to the next id <paramref name="isPingable"/> accepts, wrapping once.
        /// False when the order is empty or nothing in it qualifies; the cursor is then left alone. </summary>
        public bool TryNext(Func<ObjectId, bool> isPingable, out ObjectId objectId)
        {
            for (var offset = 0; offset < _order.Count; offset++)
            {
                var index = (_cursor + offset) % _order.Count;
                var candidate = _order[index];
                if (!isPingable(candidate)) continue;

                _cursor = (index + 1) % _order.Count;
                objectId = candidate;
                return true;
            }

            objectId = ObjectId.Null;
            return false;
        }

        private static int CompareIds(ObjectId a, ObjectId b) => a.value.CompareTo(b.value);
    }
}
