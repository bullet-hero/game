using System.Collections.Generic;

namespace BH.Services.GameEditor.Models.Search
{
    // One domain's collected entries plus the id map that makes patching cheap. Extracted from
    // SearchIndexService for one reason: this is where a desync would actually live, and the service
    // around it needs a LevelEditor and a PlayerService to construct, which puts it out of reach in
    // EditMode. Here there is no Unity type and no DI, so "an incrementally patched index equals a
    // freshly rebuilt one" is a property a test can assert directly.
    //
    // Removal is a SWAP-REMOVE, so the order entries sit in carries no meaning - every list the author
    // sees is ranked at query time (SearchService.IsBetter). The moved entry's own position has to be
    // corrected as part of the same step, and it is only the last entry when it is not the one being
    // removed; getting that wrong is the classic way an id map starts pointing at the wrong row.
    //
    // The map is keyed on the payload's INT half, which is why patching is offered for the object
    // domain alone: only int-keyed ids can be looked up this way, and only the object domain is large
    // enough (LevelRules.MaxObjects) for the difference to matter.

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
