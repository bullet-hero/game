using System.Collections.Generic;

namespace BH.Services.GameEditor.Models
{
    // Which slots the current Raw session rewrote; the only thing the override dot reads. Ancestors are
    // kept apart from own paths (filled vs hollow dot). A structural edit marks the COLLECTION's path.
    // Out of the view because UI Toolkit raises ChangeEvent only on a live panel: untestable in EditMode.

    /// <summary> The set of paths a Raw session has changed, plus their ancestors. </summary>
    public sealed class RawTouchedPaths
    {
        private readonly HashSet<string> _own = new();
        private readonly HashSet<string> _below = new();

        public int Count => _own.Count;
        public bool HasChanges => _own.Count > 0;

        public void Mark(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (!_own.Add(path)) return;

            for (var i = path.Length - 1; i > 0; i--)
            {
                var character = path[i];
                if (character != '.' && character != '[') continue;
                _below.Add(path.Substring(0, i));
            }
        }

        public bool IsTouched(string path) => path != null && _own.Contains(path);
        public bool IsTouchedBelow(string path) => path != null && _below.Contains(path);

        public void Clear()
        {
            _own.Clear();
            _below.Clear();
        }
    }
}
