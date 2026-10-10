using System.Collections.Generic;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    // PrefabFlattenService's mirror: four surfaces, one decider of what may be packed, the template's name
    // and the operation. No confirmation, unlike flatten: a pack announces itself in the hierarchy, the
    // inspector and the timeline.

    /// <summary>
    /// The one place a selection becomes a prefab template: what may be packed, what it is named,
    /// and the operation.
    /// </summary>
    public class PrefabPackService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly SelectionService _selection;
        private readonly UserLogger _logger;

        private readonly List<ObjectId> _buffer = new();

        /// <summary> What a packed selection is called when its objects cannot name it themselves. </summary>
        public const string DefaultName = "Prefab";

        public PrefabPackService(GameData gameData, LevelEditor editor, OperationPool operationPool,
            SelectionService selection, UserLogger logger)
        {
            _gameData = gameData;
            _editor = editor;
            _operationPool = operationPool;
            _selection = selection;
            _logger = logger;
        }

        // A copy some other placement owns is refused (as CanFlatten): its owner's resync would write it
        // back. A PLACEMENT is refused too (wrapping adds nesting around content with an editable template):
        // see PrefabModeService.TryResolveOpenTarget.

        /// <summary> Whether this object is one the author may pack. </summary>
        public bool CanPack(ObjectId id)
        {
            // Refused inside a template, on purpose: a nested pack must first be reasoned against
            // PrefabRules.MaxInheritanceLevel and HierarchyMath's depth budget.
            if (_gameData.ActivePrefabId != null) return false;

            var scope = ActiveScope;
            return scope != null && CanPack(scope, id);
        }

        /// <summary> <see cref="CanPack(ObjectId)"/> over any scope, which the AI batch asks too. A template is
        /// never one. </summary>
        public static bool CanPack(IObjectScope scope, ObjectId id)
        {
            if (scope is Prefab) return false;
            if (!scope.Objects.TryGetValue(id, out var obj)) return false;
            if (obj is PrefabObject) return false;
            return !PrefabMaterializer.TryFindOwningPlacement(scope, id, out _);
        }

        /// <summary> Whether the current object selection holds anything worth offering it for. </summary>
        public bool HasPackableSelection
        {
            get
            {
                if (_selection.SelectedCount == 0) return false;
                foreach (var id in _selection.SelectedIds)
                    if (CanPack(id))
                        return true;
                return false;
            }
        }

        /// <summary> Pack every packable object in the current selection - what the command palette
        /// entry, the toolbar and the inspector button do. </summary>
        public void PackSelection()
        {
            var selected = new List<ObjectId>(_selection.SelectedCount);
            foreach (var id in _selection.SelectedIds)
                selected.Add(id);

            Pack(selected);
        }

        /// <summary> Pack one object - what a hierarchy row offers. </summary>
        public void Pack(ObjectId id) => Pack(new[] { id });

        /// <summary> Pack every object in the list that can be. Anything that cannot is dropped here
        /// rather than refused by the operation. </summary>
        public void Pack(IReadOnlyList<ObjectId> ids)
        {
            _buffer.Clear();
            if (ids != null)
                foreach (var id in ids)
                    if (CanPack(id))
                        _buffer.Add(id);

            if (_buffer.Count == 0) return;

            // Refused BEFORE anything is written, not by the materializer afterwards: past the cap
            // PrefabMaterializer refuses to materialize at all, and by then the originals are gone -
            // an author would watch the selection vanish into an empty placement.
            if (WouldExceedDepth(_buffer))
            {
                _logger.WarnKey("editor_prefabs_pack-too-deep", LevelRules.MaxObjectDepth);
                return;
            }

            var targets = _buffer.ToArray();
            var operation = _operationPool.Get<OpLevelObjectPrefabPack>();
            operation.Init(targets, ResolveName(targets));

            // Selecting what the pack produced is the "genuine consequence of the operation itself"
            // case ExecuteAndSelect documents: the objects the author had selected do not exist any
            // more, and the placement standing in for them is what every panel should now show.
            _editor.ExecuteAndSelect(operation, _gameData, _selection,
                () => operation.CreatedObjectId.IsValid()
                    ? new[] { operation.CreatedObjectId }
                    : null);
        }

        // The placement adds one level above every root it swallows: the deepest subtree, measured from its
        // own parent, as HierarchyMath.WouldExceedDepth sums a reparenting.
        private bool WouldExceedDepth(IReadOnlyList<ObjectId> ids)
        {
            var scope = ActiveScope;
            return scope != null && WouldExceedDepth(scope, ids);
        }

        /// <summary> Whether packing <paramref name="ids"/> would nest deeper than the format allows. </summary>
        public static bool WouldExceedDepth(IObjectScope scope, IReadOnlyList<ObjectId> ids)
        {
            for (var i = 0; i < ids.Count; i++)
            {
                if (!scope.Objects.TryGetValue(ids[i], out var obj)) continue;

                var parentDepth = HierarchyMath.GetDepth(scope, obj.ParentObjectId);
                if (parentDepth < 0) return true;
                if (parentDepth + 1 + HierarchyMath.GetSubtreeHeight(scope, ids[i]) > LevelRules.MaxObjectDepth)
                    return true;
            }

            return false;
        }

        // One object names the template after itself, several have no one name to take - and a
        // generated "Prefab 3" would be a number the author has to correct anyway. Renaming lives in
        // Level Settings' Prefabs tab and in the inspector, so the name is never a modal here.
        private string ResolveName(IReadOnlyList<ObjectId> ids) => ResolveName(ActiveScope, ids);

        /// <summary> The name a pack takes when none is given. </summary>
        public static string ResolveName(IObjectScope scope, IReadOnlyList<ObjectId> ids)
        {
            if (ids.Count != 1 || scope == null) return DefaultName;
            if (!scope.Objects.TryGetValue(ids[0], out var obj)) return DefaultName;
            return string.IsNullOrWhiteSpace(obj.Name) ? DefaultName : obj.Name;
        }

        private IObjectScope ActiveScope => _gameData.ValidLevel
            ? _gameData.ActiveObjectScope ?? _gameData.Level.Game
            : null;
    }
}