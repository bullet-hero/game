using System.Collections.Generic;

namespace BH.Services.GameEditor.Models
{
    // Which slots the current Raw session has rewritten, and the only thing the override dot reads.
    //
    // Ancestors are recorded alongside the path itself, because a change three levels down a COLLAPSED
    // branch has to be visible from the row the author can actually see - a dot only on the edited row
    // means a session looks empty until every branch is opened. Own and below are kept apart rather
    // than merged so the two can be drawn differently: filled means "this field", hollow means
    // "something under this".
    //
    // A structural edit marks the COLLECTION's path, not the item's: a removed item has no path any
    // more, and an appended one has a path that shifts the moment anything before it is removed.
    //
    // Extracted out of the view for the reason this folder keeps extracting things: UI Toolkit
    // dispatches ChangeEvent only for a control on a live panel, so logic living inside a
    // VisualElement is untestable in EditMode by construction.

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
