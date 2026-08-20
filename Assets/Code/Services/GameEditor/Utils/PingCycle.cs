using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Utils
{
    // The walk order is SORTED, never the order the ids arrived in: the selection lives in a
    // NativeHashSet, whose enumeration order is a bucket layout and changes when the set grows, so
    // "the next one" would silently mean a different object after an unrelated insertion. Sorting by
    // the raw id also gives the author the one order they can predict from the level itself -
    // creation order - rather than one only the container knows.
    //
    // The cursor survives everything EXCEPT a rebuild, which is the whole contract: pressing Ping
    // repeatedly walks the selection, and touching the selection starts the walk over. That is why
    // the caller decides when to rebuild (on the selection's own change channel) instead of this
    // type re-reading the set and guessing whether it moved.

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

        // Candidates are SKIPPED rather than removed: an object absent from the current frame is
        // still selected and comes back the moment the playhead reaches its span, so dropping it
        // from the order would renumber the walk on every frame change. Scanning the whole order
        // once - not just the entry under the cursor - is what makes a selection whose visible half
        // is a minority still ping every press instead of stalling on an invisible entry.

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
