using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using Unity.Collections;

namespace BH.Services.GameEditor.Services
{
    // "Fold what I have in front of me" for surfaces with no clip to double-click (palette, shortcut): what a
    // double click on a clip does, on the selection. It writes nothing to the level - view state, so no
    // operation, undo step or busy slot.
    public sealed class TimelineFoldService
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly ExpansionService _expansions;

        public TimelineFoldService(GameData gameData, SelectionService selection,
            ExpansionService expansions)
        {
            _gameData = gameData;
            _selection = selection;
            _expansions = expansions;
        }

        /// <summary> Whether anything pointed at right now has a subtree to fold. What the command's
        /// availability polls, so the palette does not offer a press that does nothing. </summary>
        public bool CanFold
        {
            get
            {
                var scope = _gameData.ActiveObjectScope;
                if (scope == null) return false;
                if (_selection.SelectedCount == 0) return false;

                foreach (var objectId in _selection.SelectedIds)
                {
                    if (TimelineCollapseRules.HasChildren(scope, objectId)) return true;
                }

                return false;
            }
        }

        /// <summary> Folds or unfolds everything pointed at. A mixed selection is driven to one
        /// state rather than flipped per object - a press that closed half of what it opened would
        /// be unrepeatable, and the state it is driven to is the one the FIRST foldable object is
        /// not already in. </summary>
        public void Fold()
        {
            var scope = _gameData.ActiveObjectScope;
            if (scope == null) return;

            var expansion = _expansions.Timeline;

            if (_selection.SelectedCount == 0) return;

            // A COPY, because the set is a NativeHashSet whose enumerator is not safe to hold across
            // arbitrary work - the same shape every other reader of SelectedIds here takes.
            using var ids = _selection.SelectedIds.ToNativeArray(Allocator.Temp);

            var target = ResolveTarget(scope, ids, expansion);
            if (target == null) return;

            for (var i = 0; i < ids.Length; i++)
            {
                if (!TimelineCollapseRules.HasChildren(scope, ids[i])) continue;
                if (!scope.TryGetObject(ids[i], out var selected)) continue;

                expansion.Set(ids[i], selected.GetModelType(), target.Value);
            }

            _expansions.Notify();
        }

        // Null = nothing in this selection folds anything, so the press does nothing at all.
        private static bool? ResolveTarget(IObjectScope scope, NativeArray<ObjectId> ids,
            HierarchyExpansion expansion)
        {
            for (var i = 0; i < ids.Length; i++)
            {
                if (!TimelineCollapseRules.HasChildren(scope, ids[i])) continue;
                if (!scope.TryGetObject(ids[i], out var obj)) continue;

                return !expansion.IsExpanded(ids[i], obj.GetModelType());
            }

            return null;
        }
    }
}
