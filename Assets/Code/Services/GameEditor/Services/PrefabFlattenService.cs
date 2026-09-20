using System.Collections.Generic;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Services
{
    // THREE SURFACES OFFER FLATTENING AND ONLY ONE OF THEM MAY DECIDE WHAT IT MEANS. The inspector
    // button, the hierarchy's row menu and the command palette all reach the same question - is this
    // object flattenable, how many objects does the author actually lose the link to, and did they
    // confirm - and three copies of that answer is three chances for one of them to drift into
    // offering a flatten the operation then refuses. The views own the gesture; this owns everything
    // after it.
    //
    // The confirmation is not because flattening is destructive - it is one undo step and it deletes
    // nothing - but because it is INVISIBLE: the level looks pixel-identical afterwards, so an
    // accidental press is something an author discovers much later, when a template edit stops
    // reaching a placement that no longer exists.

    /// <summary>
    /// The one place a prefab placement gets flattened from: what may be flattened, what that costs,
    /// the confirmation, and the operation.
    /// </summary>
    public class PrefabFlattenService
    {
        private const string SubjectOneKey = "editor_prefab-flatten_confirm-one";
        private const string SubjectManyKey = "editor_prefab-flatten_confirm-many";
        private const string BodyKey = "editor_prefab-flatten_confirm-body";
        private const string RecursiveKey = "editor_prefab-flatten_recursive";

        private readonly GameData _gameData;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly SelectionService _selection;
        private readonly DangerousActionView _dangerousAction;
        private readonly ILocalizedText _text;

        private readonly List<ObjectId> _buffer = new();
        private readonly List<ObjectId> _chain = new();

        public PrefabFlattenService(GameData gameData, LevelEditor editor, OperationPool operationPool,
            SelectionService selection, DangerousActionView dangerousAction, ILocalizedText text)
        {
            _gameData = gameData;
            _editor = editor;
            _operationPool = operationPool;
            _selection = selection;
            _dangerousAction = dangerousAction;
            _text = text;
        }

        // A placement that is itself another placement's materialized copy is excluded rather than
        // silently redirected to its owner: the author pointed at one object and would get a
        // different, larger edit. OpLevelObjectPrefabFlatten refuses the same case, so a surface
        // that skips this check produces a menu entry that does nothing but log.

        /// <summary> Whether this object is a placement the author may flatten. </summary>
        public bool CanFlatten(ObjectId id)
        {
            // Refused inside a template, for PrefabPackService.CanPack's reason - it is the inverse
            // gesture and became reachable the same way.
            if (_gameData.ActivePrefabId != null) return false;

            var scope = ActiveScope;
            if (scope == null) return false;
            if (!scope.Objects.TryGetValue(id, out var obj) || obj is not PrefabObject) return false;
            return !PrefabMaterializer.TryFindOwningPlacement(scope, id, out _);
        }

        /// <summary> Whether the current object selection holds anything worth offering it for. </summary>
        public bool HasFlattenableSelection
        {
            get
            {
                if (_selection.SelectedCount == 0) return false;
                foreach (var id in _selection.SelectedIds)
                    if (CanFlatten(id))
                        return true;
                return false;
            }
        }

        /// <summary> Flatten every flattenable placement in the current selection, after the author
        /// confirms - what the command palette entry does. </summary>
        public void RequestFlattenSelection()
        {
            var selected = new List<ObjectId>(_selection.SelectedCount);
            foreach (var id in _selection.SelectedIds)
                selected.Add(id);

            RequestFlatten(selected);
        }

        /// <summary> Flatten one placement, after the author confirms. </summary>
        public void RequestFlatten(ObjectId id) => RequestFlatten(new[] { id });

        /// <summary> Flatten every placement in the list that can be, after the author confirms.
        /// Anything that cannot is dropped here rather than refused by the operation. </summary>
        public void RequestFlatten(IReadOnlyList<ObjectId> ids)
        {
            _buffer.Clear();
            if (ids != null)
                foreach (var id in ids)
                    if (CanFlatten(id))
                        _buffer.Add(id);

            if (_buffer.Count == 0) return;

            var targets = _buffer.ToArray();

            // THE SWITCH OPENS OFF EVERY TIME, and that is the new default rather than a suggestion:
            // ticking it is the OLD behaviour, where one press also unlinked every template nested
            // inside the one pointed at. A flatten is already the invisible edit this confirmation
            // exists for - an unasked-for recursive one is that twice over.
            _dangerousAction.OpenWithOption(Message(targets), _text.Get(RecursiveKey),
                recursive => Flatten(targets, recursive));
        }

        private void Flatten(IReadOnlyList<ObjectId> ids, bool recursive)
            => _editor.ExecuteForEach<OpLevelObjectPrefabFlatten, ObjectId>(_operationPool, _gameData, ids,
                (operation, id) => operation.Init(id, recursive));

        // The number that matters to the author is how many OBJECTS stop following their template,
        // not how many placements are selected - a placement standing for two hundred materialized
        // copies and one standing for two read identically otherwise.
        //
        // IT COUNTS THE WHOLE CHAIN WHATEVER THE SWITCH SAYS, deliberately: the sentence is written
        // before the author has answered, and a number that moved as they ticked a box would be
        // read as the cost of ticking it rather than as the ceiling it is. The chain is what a
        // flatten can reach; the switch decides how much of that reach is taken.
        private string Message(IReadOnlyList<ObjectId> ids)
        {
            var objects = 0;
            var scope = ActiveScope;
            for (var i = 0; i < ids.Count; i++)
            {
                if (scope == null || !scope.Objects.TryGetValue(ids[i], out var obj)
                    || obj is not PrefabObject placement) continue;

                _chain.Clear();
                PrefabFlattenUtils.CollectChain(scope, placement, _chain);
                objects += _chain.Count;
                foreach (var chainId in _chain)
                    if (scope.Objects.TryGetValue(chainId, out var chainObj) && chainObj is PrefabObject nested)
                        objects += nested.ObjectIds.Count;
            }

            // THREE KEYS RATHER THAN ONE FORMAT STRING, because the two halves answer different
            // questions: how many placements the author pointed at, and how many objects that
            // costs. Only the first has a singular form worth writing out, and a language whose
            // plural agreement differs from English needs the count in a sentence of its own
            // anyway.
            var subject = ids.Count == 1
                ? _text.Get(SubjectOneKey)
                : _text.Get(SubjectManyKey, ids.Count);

            return $"{subject}\n\n{_text.Get(BodyKey, objects)}";
        }

        private IObjectScope ActiveScope => _gameData.ValidLevel
            ? _gameData.ActiveObjectScope ?? _gameData.Level.Game
            : null;
    }
}
