using System.Collections.Generic;

namespace BH.Services.Shared.Search.Models
{
    // One domain's entries plus the id map that makes patching cheap, split out so "patched equals rebuilt"
    // is testable with no LevelEditor. Removal is a SWAP-REMOVE: correct the moved entry's map position in
    // the same step. Keyed on the payload's INT half, so only the object domain can be patched.

    /// <summary> One domain's entries, patchable by id. </summary>
    public class SearchDomainIndex
    {
        private readonly List<SearchEntry> _entries = new();
        private readonly Dictionary<int, int> _positionById = new();

        /// <summary>Whether this domain must be collected again before it can be read.</summary>
        public bool Dirty { get; set; } = true;

        public IReadOnlyList<SearchEntry> Entries => _entries;
        public int Count => _entries.Count;

        /// <summary> The list a source appends into. Only valid between Clear and BuildIdMap. </summary>
        public List<SearchEntry> Buffer => _entries;

        public void Clear()
        {
            _entries.Clear();
            _positionById.Clear();
        }

        /// <summary> Indexes what a collection pass appended, making the domain patchable. </summary>
        public void BuildIdMap()
        {
            _positionById.Clear();
            for (var i = 0; i < _entries.Count; i++)
                _positionById[_entries[i].Payload.Int] = i;
        }

        public bool TryGetPosition(int id, out int position) => _positionById.TryGetValue(id, out position);

        /// <summary>
        /// Re-reads one entry: replaces it, adds it if it was not there, or drops it when
        /// <paramref name="exists"/> is false because the thing it named is gone.
        /// </summary>
        public void Patch(int id, bool exists, in SearchEntry entry)
        {
            var known = _positionById.TryGetValue(id, out var position);

            if (exists && known)
            {
                _entries[position] = entry;
                return;
            }
            if (exists)
            {
                _positionById[id] = _entries.Count;
                _entries.Add(entry);
                return;
            }
            if (!known) return;

            var last = _entries.Count - 1;
            if (position != last)
            {
                var moved = _entries[last];
                _entries[position] = moved;
                _positionById[moved.Payload.Int] = position;
            }

            _entries.RemoveAt(last);
            _positionById.Remove(id);
        }
    }
}
