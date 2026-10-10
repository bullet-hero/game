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
    // Three surfaces offer flatten and only this decides what it means (flattenable? how many objects lose
    // the link? confirmed?). The confirmation is because it is INVISIBLE (the level looks identical
    // afterwards), not because it is destructive.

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

        // A placement that is another's materialized copy is excluded, not redirected to its owner (a larger
        // edit than pointed at); OpLevelObjectPrefabFlatten refuses it too.

        /// <summary> Whether this object is a placement the author may flatten. </summary>
        public bool CanFlatten(ObjectId id)
        {
            // Refused inside a template, for PrefabPackService.CanPack's reason - it is the inverse
            // gesture and became reachable the same way.
            if (_gameData.ActivePrefabId != null) return false;

            var scope = ActiveScope;
            return scope != null && CanFlatten(scope, id);
        }

        /// <summary> <see cref="CanFlatten(ObjectId)"/> over any scope, which the AI batch asks too. A template is
        /// never one. </summary>
        public static bool CanFlatten(IObjectScope scope, ObjectId id)
        {
            if (scope is Prefab) return false;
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

            // The switch opens OFF every time: ticking it is the old behaviour (also unlinking every nested
            // template), an unasked recursive edit on top of an invisible one.
            _dangerousAction.OpenWithOption(Message(targets), _text.Get(RecursiveKey),
                recursive => Flatten(targets, recursive));
        }

        private void Flatten(IReadOnlyList<ObjectId> ids, bool recursive)
            => _editor.ExecuteForEach<OpLevelObjectPrefabFlatten, ObjectId>(_operationPool, _gameData, ids,
                (operation, id) => operation.Init(id, recursive));

        // The number is OBJECTS that stop following their template, not placements. It counts the WHOLE chain
        // whatever the switch says: it is the ceiling, and a number moving as the box is ticked would read as
        // its cost.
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

            // Three keys, not one format string: only the placement count has a singular, and a language with
            // other plural agreement needs the count in a sentence of its own.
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
