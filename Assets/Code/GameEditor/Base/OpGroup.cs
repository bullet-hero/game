using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    // Undo applies the children in REVERSE order, and that is a correctness requirement rather than
    // symmetry for its own sake: the operations a group holds do not commute. A group deleting a
    // parent and its child restores nothing if the child is re-added before the parent exists, and
    // a group of OpLevelObjectParent reparents lands the subtree somewhere else entirely. Forward
    // Redo / reverse Undo is the only order under which "the group is one edit" actually holds.
    //
    // The group owns no scope of its own. Services.GameEditor's EditorExtensions pins
    // TargetScope/TargetCounter recursively onto every child once, right before the first Redo -
    // NOT here, per Redo, because re-deriving the scope on every replay is exactly what
    // LevelEditorOperation.TargetScope's own doc comment forbids. A child left with a null scope
    // would silently fall back to level.Game, and since ObjectId numbering is scope-relative that
    // is not a harmless miss inside Prefab Mode - it edits an unrelated object sharing the number.

    /// <summary>
    /// Several operations applied, undone and redone as one step. Children are rented from
    /// <see cref="Services.OperationPool"/> like any other operation and returned by it recursively;
    /// this type only owns their order.
    /// </summary>
    public sealed class OpGroup : LevelEditorOperation, ICompositeOperation
    {
        private readonly List<LevelEditorOperation> _children = new();
        private string _nameKey;

        public IReadOnlyList<LevelEditorOperation> Children => _children;
        public int Count => _children.Count;

        /// <summary>
        /// The key its caller passed at <see cref="Init"/>, so an editor log line or undo-history
        /// entry for a 40-clip drag reads "op_level_object_move" rather than a useless "op_level_group".
        /// </summary>
        public override string OperationNameKey => _nameKey ?? "op_level_group";

        // THE FIRST CHILD PLUS A COUNT, not every child's line: a forty-clip drag is one row and
        // one console line, and forty details in it would be neither readable nor bounded. The
        // first child is the representative for the same reason the group takes its name key -
        // every child of one gesture is the same kind of edit.
        public override string Describe(Level level)
        {
            if (_children.Count == 0) return null;

            var first = _children[0].Describe(level);
            if (_children.Count == 1) return first;

            var rest = "+" + (_children.Count - 1);
            return first == null ? rest : first + OperationDetails.Separator + rest;
        }

        // Summed rather than stored, because a child's own answer moves as it runs: a delete caches
        // its subtree on the first Redo and holds it from then on. The list is a gesture's worth of
        // children - the forty-clip drag its Describe talks about - so this stays the O(1)-in-practice
        // the base's header asks for, and it nests because a group may hold a group.
        public override int RetainedObjects
        {
            get
            {
                var total = 0;
                for (var i = 0; i < _children.Count; i++)
                    total += _children[i].RetainedObjects;
                return total;
            }
        }

        public void Init(string nameKey)
        {
            _nameKey = nameKey;
        }

        public void Add(LevelEditorOperation child)
        {
            _children.Add(child);
        }

        // Clears the list but does NOT release the children - Reset has no pool reference, and
        // Dispose() routes here too, so releasing from this method would double-release. Returning
        // children is OperationPool.Release's job, and it does it BEFORE the pool resets the group
        // (by then this list is empty).
        public override void Reset()
        {
            _children.Clear();
            _nameKey = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            for (var i = 0; i < _children.Count; i++)
                _children[i].Redo(level, meta, ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            for (var i = _children.Count - 1; i >= 0; i--)
                _children[i].Undo(level, meta, ref levelState);
        }
    }
}