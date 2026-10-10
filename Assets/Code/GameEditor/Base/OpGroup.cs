using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    // Undo applies the children in REVERSE: the operations do not commute (delete parent and child,
    // reparents). The group owns no scope: EditorExtensions pins TargetScope/TargetCounter onto every child
    // once, before the first Redo; an unpinned child edits an unrelated object in Prefab Mode.

    /// <summary>
    /// Several operations applied, undone and redone as one step; children are rented from <see
    /// cref="Services.OperationPool"/> and returned by it, this type only owns their order.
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

        // The FIRST child plus a count: a forty-clip drag is one row and one console line, and every child of
        // a gesture is the same kind of edit.
        public override string Describe(Level level)
        {
            if (_children.Count == 0) return null;

            var first = _children[0].Describe(level);
            if (_children.Count == 1) return first;

            var rest = "+" + (_children.Count - 1);
            return first == null ? rest : first + OperationDetails.Separator + rest;
        }

        // Summed, not stored: a child's own answer moves as it runs (a delete caches its subtree on first
        // Redo). O(1) in practice, as a gesture holds few children; nests because a group may hold a group.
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

        // Empty, or every child declined: the group changed nothing. Some refusing is still an applied group.
        public override bool WasRefused
        {
            get
            {
                for (var i = 0; i < _children.Count; i++)
                    if (!_children[i].WasRefused)
                        return false;
                return true;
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

        // Clears the list but does NOT release the children: Dispose() routes here too (double release).
        // OperationPool.Release returns them BEFORE the pool resets the group.
        public override void Reset()
        {
            _children.Clear();
            _nameKey = null;
        }

        // Atomic over exceptions: a child throwing undoes the ones before it, in reverse, then rethrows. A
        // child that throws halfway keeps its own partial write - only whole children are rolled back.
        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var i = 0;
            try
            {
                for (; i < _children.Count; i++)
                    _children[i].Redo(level, meta, ref levelState);
            }
            catch
            {
                for (var k = i - 1; k >= 0; k--)
                    _children[k].Undo(level, meta, ref levelState);
                throw;
            }
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            for (var i = _children.Count - 1; i >= 0; i--)
                _children[i].Undo(level, meta, ref levelState);
        }
    }
}