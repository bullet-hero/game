using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Utils
{
    // Children accumulate in the builder's own list and the OpGroup is rented only at Commit: zero operations
    // execute NOTHING, one executes ITSELF unwrapped (the single-target path stays bit-identical); renting
    // early would race un-parenting against OperationPool.Release. Discard returns an unused operation.

    /// <summary> Accumulates operations and applies them as one undo step. Dispose without <see
    /// cref="Commit"/> returns everything rented so far to the pool, so an abandoned builder leaks nothing.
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

        /// <summary> What <see cref="Commit"/> executed: the lone child, else the group. Null until then and
        /// when it was refused (released). Callers folding a selection change write snapshots onto it.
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

        /// <summary> Applies everything accumulated. False when there was nothing to do, or when
        /// <see cref="LevelEditor.Execute"/> refused it. </summary>
        public bool Commit()
        {
            if (_committed) return false;

            // Refused here as well as in LevelEditor.Execute: a committed builder never disposes its
            // children, so `Committed` would hold an already-reset pooled instance that selection snapshots
            // are written onto.
            if (_editor.IsLocked) return false;

            _committed = true;

            if (_children.Count == 0) return false;

            if (_children.Count == 1)
            {
                var single = _children[0];
                if (!_editor.Execute(single, _gameData)) return false;
                Committed = single;
                return true;
            }

            var group = _pool.Get<OpGroup>();
            // Falling back to the first child's key rather than to "op_level_group" is what keeps the
            // editor log and any future undo history readable: a forty-clip drag reads as the move
            // it is. OpGroup's own fallback only covers a group nobody named at all.
            group.Init(_nameKey ?? _children[0].OperationNameKey);
            for (var i = 0; i < _children.Count; i++)
                group.Add(_children[i]);

            if (!_editor.Execute(group, _gameData)) return false;
            Committed = group;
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