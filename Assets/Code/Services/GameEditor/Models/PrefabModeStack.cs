using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Models
{
    // A template already on the stack may not be pushed again: on legal data that is a navigation loop
    // with no bottom, and it is what makes Pop a RETURN. The depth bound is the format's own,
    // PrefabRules.MaxInheritanceLevel. Both refusals: Docs/Editor/PREFAB_MODE.md.

    /// <summary> The open Prefab Mode sessions, innermost last. The pure half of PrefabModeService:
    /// no Unity types and no DI, so it is the part that can be unit-tested. </summary>
    public class PrefabModeStack
    {
        private readonly List<PrefabModeFrame> _frames = new();

        public int Depth => _frames.Count;

        public bool IsActive => _frames.Count > 0;

        /// <summary> The session being edited right now - null when none is. </summary>
        public PrefabModeFrame Top => _frames.Count > 0 ? _frames[^1] : null;

        /// <summary> Every open session, OUTERMOST FIRST - the order the breadcrumb reads. </summary>
        public IReadOnlyList<PrefabModeFrame> Frames => _frames;

        /// <summary> Whether <paramref name="prefabId"/> is already open further out. </summary>
        public bool Contains(PrefabId prefabId)
        {
            // Linear on purpose: the depth is bounded by PrefabRules.MaxInheritanceLevel.
            for (var i = 0; i < _frames.Count; i++)
                if (_frames[i].PrefabId == prefabId)
                    return true;

            return false;
        }

        /// <summary> Whether a session for <paramref name="prefabId"/> may be opened on top of the
        /// ones already open - the two refusals above, and nothing else. </summary>
        public bool CanPush(PrefabId prefabId)
            => Depth < PrefabRules.MaxInheritanceLevel && !Contains(prefabId);

        public void Push(PrefabModeFrame frame) => _frames.Add(frame);

        /// <summary> Closes the innermost session and hands it back - null when none was open. </summary>
        public PrefabModeFrame Pop()
        {
            if (_frames.Count == 0) return null;

            var frame = _frames[^1];
            _frames.RemoveAt(_frames.Count - 1);
            return frame;
        }

        public void Clear() => _frames.Clear();
    }
}
