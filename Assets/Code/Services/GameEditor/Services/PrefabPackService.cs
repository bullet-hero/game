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
    // PrefabFlattenService's mirror image, and it exists for the same reason that one does: four
    // surfaces offer packing - the inspector button, the hierarchy's row menu, the viewport menu and
    // the command palette - and only one of them may decide what it means. The views own the
    // gesture; this owns what may be packed, what the template is called, and the operation.
    //
    // There is NO confirmation here, unlike flattening. Flattening is invisible - the level looks
    // pixel-identical while a link the author cannot see is gone - whereas a pack replaces the
    // selection with one placement that says so in the hierarchy, the inspector and the timeline. It
    // is one undo step either way; only the flatten needs the author to have meant it.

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

        // A copy some other placement owns is refused rather than silently redirected to its owner:
        // the author pointed at one object and would get a different, larger edit, and packing the
        // copy itself would leave the level with both it and the pack, since the owner's next resync
        // writes it straight back. Same refusal PrefabFlattenService.CanFlatten makes, for the same
        // reason - and the operation drops such an object again when it is reached as a CHILD of a
        // packable root, which no surface can see.
        //
        // A PLACEMENT ITSELF IS REFUSED TOO, which its materialized children already were. Wrapping
        // one template in another is legal in the format and is never what the gesture meant: the
        // author pointed at something that IS a prefab, and "make a prefab of it" adds a level of
        // nesting around content that already has an editable template one click away. What the
        // surfaces offer on such an object instead is the way IN - see
        // PrefabModeService.TryResolveOpenTarget, which answers for the placement and for its
        // children with the one placement either of them belongs to.

        /// <summary> Whether this object is one the author may pack. </summary>
        public bool CanPack(ObjectId id)
        {
            // REFUSED INSIDE A TEMPLATE, and deliberately so rather than by accident. This was
            // unreachable only because the selection was always empty there; it became reachable the
            // moment Prefab Mode got one. Packing a sub-selection of a template into a nested
            // template is a real feature, but it has to be reasoned against PrefabRules
            // .MaxInheritanceLevel and HierarchyMath's depth budget first, so it is not one this
            // side effect gets to introduce.
            if (_gameData.ActivePrefabId != null) return false;

            var scope = ActiveScope;
            if (scope == null) return false;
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

        // The placement adds one level above every root it swallows, so the chain that breaches the
        // cap is the deepest subtree in the selection, measured from its own parent - the same sum
        // HierarchyMath.WouldExceedDepth makes for a reparenting, which is what a pack is to
        // everything below it.
        private bool WouldExceedDepth(IReadOnlyList<ObjectId> ids)
        {
            var scope = ActiveScope;
            if (scope == null) return false;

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
        private string ResolveName(IReadOnlyList<ObjectId> ids)
        {
            var scope = ActiveScope;
            if (ids.Count != 1 || scope == null) return DefaultName;
            if (!scope.Objects.TryGetValue(ids[0], out var obj)) return DefaultName;
            return string.IsNullOrWhiteSpace(obj.Name) ? DefaultName : obj.Name;
        }

        private IObjectScope ActiveScope => _gameData.ValidLevel
            ? _gameData.ActiveObjectScope ?? _gameData.Level.Game
            : null;
    }
}