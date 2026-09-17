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
    // "FOLD WHAT I HAVE IN FRONT OF ME", for the surfaces that have no clip to double-click: the
    // command palette, the shortcut, and any future button. It carries out what a double click on a
    // clip does, on whatever the editor currently considers pointed at - which is NOT one question,
    // and that is the whole reason this is a service rather than three lines in EditorView.
    //
    // TWO SOURCES OF "WHAT IS POINTED AT", exactly as DeleteSelectionService has: SelectionService
    // at level scope, and PrefabTimelineView's own highlight inside Prefab Mode, where
    // SelectionService is a deliberate no-op (see SelectionService.Select). Resolving that in the
    // view would put the same branch in a second place and let the two answer differently.
    //
    // IT WRITES NOTHING TO THE LEVEL. Folding is view state, so there is no operation, no undo step
    // and no busy slot - which is also why an object with no children is answered with nothing at
    // all rather than with an empty fold.
    public sealed class TimelineFoldService
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly PrefabModeService _prefabModeService;
        private readonly PrefabTimelineView _prefabTimeline;
        private readonly ExpansionService _expansions;

        public TimelineFoldService(GameData gameData, SelectionService selection,
            PrefabModeService prefabModeService, PrefabTimelineView prefabTimeline,
            ExpansionService expansions)
        {
            _gameData = gameData;
            _selection = selection;
            _prefabModeService = prefabModeService;
            _prefabTimeline = prefabTimeline;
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

                if (_prefabModeService.IsActive)
                    return _prefabTimeline.HighlightedObjectId is { } highlighted
                           && TimelineCollapseRules.HasChildren(scope, highlighted);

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

            if (_prefabModeService.IsActive)
            {
                if (_prefabTimeline.HighlightedObjectId is not { } highlighted) return;
                if (!TimelineCollapseRules.HasChildren(scope, highlighted)) return;
                if (!scope.TryGetObject(highlighted, out var obj)) return;

                var type = obj.GetModelType();
                expansion.Set(highlighted, type, !expansion.IsExpanded(highlighted, type));
                _expansions.Notify();
                return;
            }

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
