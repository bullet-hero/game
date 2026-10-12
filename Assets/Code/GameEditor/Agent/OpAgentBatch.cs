using System;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.Shared.Logging;

namespace BH.GameEditor.Agent
{
    // Nothing is rented before the first Redo: a step can only Init operations whose target exists, and a
    // creation mints its id inside its own Redo. The children therefore never exist when Execute pins the
    // scope, so this copies its own pin onto each child before that child runs.

    /// <summary>
    /// An AI batch as one undo step. The first Redo applies step by step and, on the first failure, undoes
    /// what it did and declines; later Redo and Undo replay the children like <see cref="OpGroup"/>.
    /// </summary>
    public sealed class OpAgentBatch : LevelEditorOperation, ICompositeOperation
    {
        private readonly List<LevelEditorOperation> _children = new();
        private readonly List<LevelEditorOperation> _pending = new();

        private IReadOnlyList<IAgentStep> _steps;
        private AgentStepContext _context;
        private OperationPool _pool;
        private string _caption;
        private bool _applied;
        private bool _refused;

        public IReadOnlyList<LevelEditorOperation> Children => _children;

        /// <summary> The node name key every AI batch carries in the history. </summary>
        public const string NameKey = "op_group_ai-batch";

        public override string OperationNameKey => NameKey;

        public override string OperationCaption => _caption;

        public override bool WasRefused => _refused;

        /// <summary> The step that failed, or -1. Cleared by <see cref="Reset"/>, so a caller reads
        /// <see cref="AgentStepContext.FailureIndex"/> once Execute has released a refused batch. </summary>
        public int FailureIndex { get; private set; } = -1;

        /// <summary> Why it failed, or null. </summary>
        public string FailureReason { get; private set; }

        // Counts the low-level edits, not the ops of the request: a create alone is several.
        public override string Describe(Level level)
            => _children.Count == 1 ? "1 edit" : _children.Count + " edits";

        // Summed, not stored: a delete caches its subtree on its first Redo.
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

        public void Init(string caption, OperationPool pool, AgentStepContext context,
            IReadOnlyList<IAgentStep> steps)
        {
            _caption = caption;
            _pool = pool;
            _context = context;
            _steps = steps;
        }

        // Releases nothing: OperationPool.Release returned the children through ICompositeOperation first.
        public override void Reset()
        {
            _children.Clear();
            _pending.Clear();
            _steps = null;
            _context = null;
            _pool = null;
            _caption = null;
            _applied = false;
            _refused = false;
            FailureIndex = -1;
            FailureReason = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_applied)
            {
                Replay(level, meta, ref levelState);
                return;
            }

            _refused = false;
            _context.Bind(TargetScope ?? level.Game, TargetCounter ?? (IObjectIdCounter)level.Settings,
                level.Settings.Fps);

            for (var index = 0; index < _steps.Count; index++)
            {
                if (!RunStep(index, level, meta, ref levelState)) return;
            }

            _context.CurrentStep = -1;
            _applied = true;
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_refused) return;

            for (var i = _children.Count - 1; i >= 0; i--)
                _children[i].Undo(level, meta, ref levelState);
        }

        // False when the step failed: everything is already rolled back and _refused is set.
        private bool RunStep(int index, Level level, LevelMeta meta, ref LevelState levelState)
        {
            var step = _steps[index];
            _pending.Clear();

            bool prepared;
            string error;
            try
            {
                _context.CurrentStep = index;
                prepared = step.TryPrepare(_context, level, meta, ref levelState, _pending, out error);
            }
            catch
            {
                RollBack(level, meta, ref levelState);
                ReleasePending(0);
                throw;
            }

            if (!prepared)
            {
                RollBack(level, meta, ref levelState);
                ReleasePending(0);
                Fail(index, error ?? $"{step.Verb} was declined.");
                return false;
            }

            var firstOfStep = _children.Count;
            for (var i = 0; i < _pending.Count; i++)
            {
                var child = _pending[i];
                child.TargetScope = TargetScope;
                child.TargetCounter = TargetCounter;
                child.SelectionSnapshotBefore = null;
                child.SelectionSnapshotAfter = null;

                try
                {
                    child.Redo(level, meta, ref levelState);
                }
                catch
                {
                    RollBack(level, meta, ref levelState);
                    ReleasePending(i);
                    throw;
                }

                if (child.WasRefused)
                {
                    RollBack(level, meta, ref levelState);
                    ReleasePending(i);
                    Fail(index, $"{step.Verb} was refused by the editor.");
                    return false;
                }

                _children.Add(child);
            }

            _pending.Clear();
            step.Applied(_context, new ChildSlice(_children, firstOfStep));
            return true;
        }

        // Releases the rented-but-never-run tail of _pending, starting at `from` (a child that threw or was
        // refused is released with it, as its writes are not ours to undo).
        private void ReleasePending(int from)
        {
            for (var i = from; i < _pending.Count; i++)
                _pool.Release(_pending[i]);
            _pending.Clear();
        }

        // Clears Children, or OperationPool.Release(batch) would release them a second time.
        private void RollBack(Level level, LevelMeta meta, ref LevelState levelState)
        {
            for (var i = _children.Count - 1; i >= 0; i--)
            {
                try
                {
                    _children[i].Undo(level, meta, ref levelState);
                }
                catch (Exception exception)
                {
                    BHLogger.LogError<OpAgentBatch>(
                        $"Rolling back {_children[i].OperationNameKey} threw: {exception}");
                }

                _pool.Release(_children[i]);
            }

            _children.Clear();
        }

        private void Fail(int index, string reason)
        {
            _refused = true;
            FailureIndex = index;
            FailureReason = reason;
            _context.Fail(index, reason);
        }

        // Atomic over exceptions, like OpGroup: a throwing child undoes the ones before it, then rethrows.
        private void Replay(Level level, LevelMeta meta, ref LevelState levelState)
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

        // What a step sees of its own children: the tail of the list from where it started.
        private sealed class ChildSlice : IReadOnlyList<LevelEditorOperation>
        {
            private readonly List<LevelEditorOperation> _source;
            private readonly int _first;

            public ChildSlice(List<LevelEditorOperation> source, int first)
            {
                _source = source;
                _first = first;
            }

            public int Count => _source.Count - _first;
            public LevelEditorOperation this[int index] => _source[_first + index];

            public IEnumerator<LevelEditorOperation> GetEnumerator()
            {
                for (var i = _first; i < _source.Count; i++) yield return _source[i];
            }

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
