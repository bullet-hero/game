using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Utils
{
    // Children accumulate in this builder's OWN list and the OpGroup is rented only at Commit, for
    // one reason: the degenerate cases have to stay honest. Zero operations must execute NOTHING
    // (an undo step that undoes nothing is worse than no step), and exactly one must execute
    // ITSELF, unwrapped - that keeps the single-target path, which is every ordinary inspector
    // field edit, bit-identical to what it has always been. Renting the group up front would mean
    // un-parenting a child from it to unwrap, and OperationPool.Release recurses into a group's
    // children, so the un-parenting and the release would race to own the same instance.
    //
    // Discard is the other half of that: an operation is rented before the caller can tell whether
    // it has anything to do (per-object clamping in a timeline drag, a per-target "already this
    // value" check in a multi-edit), so there has to be a way to hand it back unused.

    /// <summary>
    /// Accumulates operations and applies them as one undo step. Dispose without
    /// <see cref="Commit"/> returns everything rented so far to the pool, so a builder that is
    /// abandoned mid-way leaks nothing.
    /// </summary>
    public sealed class GroupBuilder : IDisposable
    {
        private readonly LevelEditor _editor;
        private readonly OperationPool _pool;
        private readonly GameData _gameData;
        private readonly string _nameKey;

        private readonly List<LevelEditorOperation> _children = new();
        private bool _committed;

        public int Count => _children.Count;

        /// <summary>
        /// What <see cref="Commit"/> actually executed - the lone child when there was one, the
        /// group otherwise. Null until then. Callers that fold a selection change into this batch's
        /// undo step write the snapshots onto it (see <c>EditorExtensions.CommitAndReselectKeys</c>).
        /// </summary>
        public LevelEditorOperation Committed { get; private set; }

        internal GroupBuilder(LevelEditor editor, OperationPool pool, GameData gameData, string nameKey)
        {
            _editor = editor;
            _pool = pool;
            _gameData = gameData;
            _nameKey = nameKey;
        }

        public TOperation Add<TOperation>() where TOperation : LevelEditorOperation
        {
            var operation = _pool.Get<TOperation>();
            _children.Add(operation);
            return operation;
        }

        /// <summary> For callers holding only a <see cref="Type"/> - see <c>KeyOperationTypes</c>. </summary>
        public LevelEditorOperation Add(Type type)
        {
            var operation = _pool.Get(type);
            _children.Add(operation);
            return operation;
        }

        /// <summary> Hands an operation rented from this builder back to the pool unused. </summary>
        public void Discard(LevelEditorOperation operation)
        {
            if (!_children.Remove(operation)) return;
            _pool.Release(operation);
        }

        /// <summary> Applies everything accumulated. Returns false when there was nothing to do. </summary>
        public bool Commit()
        {
            if (_committed) return false;

            // Refused here rather than inside LevelEditor.Execute, even though that refuses too: a
            // committed builder never disposes its children, so letting the call through would hand
            // `Committed` a pooled instance that had already been reset - and the callers folding a
            // selection change into this step write their snapshots onto exactly that reference.
            if (_editor.IsLocked) return false;

            _committed = true;

            if (_children.Count == 0) return false;

            if (_children.Count == 1)
            {
                Committed = _children[0];
                _editor.Execute(Committed, _gameData);
                return true;
            }

            var group = _pool.Get<OpGroup>();
            // Falling back to the first child's key rather than to "op_level_group" is what keeps the
            // editor log and any future undo history readable: a forty-clip drag reads as the move
            // it is. OpGroup's own fallback only covers a group nobody named at all.
            group.Init(_nameKey ?? _children[0].OperationNameKey);
            for (var i = 0; i < _children.Count; i++)
                group.Add(_children[i]);

            Committed = group;
            _editor.Execute(group, _gameData);
            return true;
        }

        public void Dispose()
        {
            if (_committed) return;

            for (var i = 0; i < _children.Count; i++)
                _pool.Release(_children[i]);
            _children.Clear();
        }
    }
}