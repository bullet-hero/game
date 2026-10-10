using System;
using System.Collections.Generic;
using BH.GameEditor.Base;

namespace BH.GameEditor.Services
{
    // A tree, not two ring buffers: the graph OWNS every operation (one owner, one capacity), PreferredChild
    // keeps Ctrl+Z/Ctrl+Y as before, and lanes are assigned once and never compacted.
    // Docs/Architecture/OPERATION_GRAPH.md

    /// <summary> The session's operation tree: what was applied, from what state, and where the
    /// author currently stands in it. Owns every operation it holds. </summary>
    public sealed class OperationGraph : IDisposable
    {
        private readonly OperationPool _operationPool;

        // Creation order, which is also Id order. Scanned only when the capacity is exceeded, which
        // is once per Add past the limit - a linear pass over a few hundred nodes, against a tree
        // walk that would have to find the same answer anyway.
        private readonly List<OperationNode> _all = new();

        private readonly HashSet<OperationNode> _protected = new();
        private readonly HashSet<OperationNode> _removed = new();

        private int _idCounter;
        private int _laneCounter;

        private OperationNode _savedNode;
        private bool _savedNodeEvicted;

        // What the most recent Add overwrote, for TryRetractLast; cleared by anything that moves Current.
        private OperationNode _lastAdded;
        private OperationNode _lastAddedPreviousPreferred;
        private bool _lastAddedForked;

        /// <summary> How many nodes the graph holds before it starts evicting. </summary>
        public int Capacity { get; }

        // The second budget, and the one that bounds memory: Capacity counts nodes, a node costs what its
        // operation cached. It caps accumulation, not one edit (the live path is protected).
        // Docs/Architecture/OPERATION_GRAPH.md

        /// <summary> How many cached level objects every operation in the graph may hold between
        /// them before the oldest branch is dropped. Zero is no ceiling at all, which is what a
        /// desktop resolves to - see Core's HistoryBudgetPlanner. </summary>
        public int ObjectCapacity { get; }

        /// <summary> The state every branch grows from. Carries no operation. </summary>
        public OperationNode Root { get; private set; }

        /// <summary> Where the author stands: the last operation applied to the level. </summary>
        public OperationNode Current { get; private set; }

        /// <summary> Every node, oldest first. </summary>
        public IReadOnlyList<OperationNode> Nodes => _all;

        /// <summary> Node count, root included. </summary>
        public int Count => _all.Count;

        // RECOMPUTED, NEVER ACCUMULATED: Add runs BEFORE Redo, so a total sampled at Add reads zero for the
        // deletes this exists to catch. Enforced on the next edit; Current is protected either way.

        /// <summary> Cached level objects held by every operation in the graph, right now. </summary>
        public int RetainedObjects
        {
            get
            {
                var total = 0;
                for (var i = 0; i < _all.Count; i++)
                    total += _all[i].Operation?.RetainedObjects ?? 0;
                return total;
            }
        }

        public bool CanUndo => Current != Root;
        public bool CanRedo => Current.PreferredChild != null;

        /// <summary> How many operations stand between the root and <see cref="Current"/>. </summary>
        public int UndoCount => Current.Depth - Root.Depth;

        /// <summary> How far the preferred branch runs below <see cref="Current"/>. </summary>
        public int RedoCount
        {
            get
            {
                var count = 0;
                for (var node = Current.PreferredChild; node != null; node = node.PreferredChild)
                    count++;
                return count;
            }
        }

        /// <summary> The node the level was last saved at, or null when that point has been evicted
        /// or nothing has been saved yet. </summary>
        public OperationNode SavedNode => _savedNodeEvicted ? null : _savedNode;

        // A loss to the capacity is never silent: the budget is finite, so a long session WILL drop work, and
        // the History tab shows both counters (DroppedBranches, IsTruncated).

        /// <summary> How many whole branches the capacity has taken this session. </summary>
        public int DroppedBranches { get; private set; }

        /// <summary> True once the root has moved forward - the history no longer starts at the
        /// level being opened, and its first row must not claim it does. </summary>
        public bool IsTruncated { get; private set; }

        // EXACT: compares nodes (an identity), not undo depths, which two states can share and which stop
        // moving once full. An evicted checkpoint is dirty forever.

        /// <summary> True when the level has moved away from the last save point. </summary>
        public bool IsDirty => _savedNodeEvicted || Current != _savedNode;

        public OperationGraph(OperationPool operationPool, int capacity, int objectCapacity)
        {
            _operationPool = operationPool;
            Capacity = Math.Max(1, capacity);
            ObjectCapacity = Math.Max(0, objectCapacity);

            Root = new OperationNode { Id = _idCounter++, Time = DateTime.Now };
            Current = Root;
            _all.Add(Root);
            _savedNode = Root;
        }

        /// <summary> Marks the current state as saved. </summary>
        public void ResetDirty()
        {
            _savedNode = Current;
            _savedNodeEvicted = false;
        }

        // A new branch is a node added onto a node that already has children; no separate "undid something"
        // state.

        /// <summary> Records an operation applied from the current state and steps onto it. </summary>
        public OperationNode Add(LevelEditorOperation operation)
        {
            var forking = Current.Children.Count > 0;
            var previousPreferred = Current.PreferredChild;

            var node = new OperationNode
            {
                Id = _idCounter++,
                Parent = Current,
                Operation = operation,
                NameKey = operation?.OperationNameKey,
                Caption = operation?.OperationCaption,
                Time = DateTime.Now,
                Lane = forking ? ++_laneCounter : Current.Lane,
                Depth = Current.Depth + 1,
            };

            Current.Children.Add(node);
            Current.PreferredChild = node;
            Current = node;
            _all.Add(node);

            _lastAdded = node;
            _lastAddedPreviousPreferred = previousPreferred;
            _lastAddedForked = forking;

            Trim();
            return node;
        }

        // The Add half of a failed Execute. Not a full rewind: the id counter keeps moving, and whatever Trim
        // evicted inside that Add stays evicted - the next edit would have taken it anyway.

        /// <summary> Removes the node the most recent Add stepped onto, while it is still Current and
        /// childless. Does not release its operation - the caller owns it again on true. </summary>
        public bool TryRetractLast()
        {
            var node = _lastAdded;
            if (node == null || node != Current || node.Children.Count > 0) return false;

            // Trim may have slid the root onto the node itself, which also released its operation.
            var parent = node.Parent;
            if (parent == null) return false;

            parent.Children.Remove(node);
            parent.PreferredChild = parent.Children.Contains(_lastAddedPreviousPreferred)
                ? _lastAddedPreviousPreferred
                : parent.Children.Count > 0
                    ? parent.Children[^1]
                    : null;
            if (_lastAddedForked && _laneCounter == node.Lane) _laneCounter--;

            Current = parent;
            _all.Remove(node);
            node.Reset();
            ForgetLastAdded();
            return true;
        }

        /// <summary> Steps back one operation, handing back the one to revert. </summary>
        public bool TryUndo(out LevelEditorOperation operation)
        {
            if (!CanUndo)
            {
                operation = null;
                return false;
            }

            operation = Current.Operation;
            Current.Parent.PreferredChild = Current;
            Current = Current.Parent;
            ForgetLastAdded();
            return true;
        }

        /// <summary> Steps forward along the preferred branch, handing back the one to re-apply. </summary>
        public bool TryRedo(out LevelEditorOperation operation)
        {
            if (!CanRedo)
            {
                operation = null;
                return false;
            }

            Current = Current.PreferredChild;
            operation = Current.Operation;
            ForgetLastAdded();
            return true;
        }

        // One step at a time, the direction re-derived per step: Trim may evict between frames of a jump, so
        // a list planned up front could name a gone node (Docs/Architecture/OPERATION_GRAPH.md).

        /// <summary> Moves one operation toward <paramref name="target"/>. False once there, or when
        /// the target is no longer reachable. </summary>
        public bool TryStepToward(OperationNode target, out LevelEditorOperation operation, out bool isUndo)
        {
            operation = null;
            isUndo = false;

            if (target == null || target == Current || !Contains(target)) return false;
            ForgetLastAdded();

            // Target below us: descend into the child that leads to it, and make that the preferred
            // branch - a jump means "this line is the one I am on now", the same way a checkout does.
            var childOnPath = FindChildOnPathTo(target);
            if (childOnPath != null)
            {
                Current.PreferredChild = childOnPath;
                Current = childOnPath;
                operation = Current.Operation;
                return true;
            }

            if (Current.Parent == null) return false;

            operation = Current.Operation;
            Current.Parent.PreferredChild = Current;
            Current = Current.Parent;
            isUndo = true;
            return true;
        }

        /// <summary> How many steps <see cref="TryStepToward"/> needs to reach
        /// <paramref name="target"/> from where it stands now. </summary>
        public int CountStepsTo(OperationNode target)
        {
            if (target == null || !Contains(target)) return 0;

            var steps = 0;
            var a = Current;
            var b = target;

            while (a.Depth > b.Depth)
            {
                a = a.Parent;
                steps++;
            }

            while (b.Depth > a.Depth)
            {
                b = b.Parent;
                steps++;
            }

            while (a != b)
            {
                a = a.Parent;
                b = b.Parent;
                steps += 2;
            }

            return steps;
        }

        /// <summary> True while <paramref name="node"/> still hangs off the live root. </summary>
        public bool Contains(OperationNode node)
        {
            for (var walk = node; walk != null; walk = walk.Parent)
                if (walk == Root)
                    return true;
            return false;
        }

        // What can go without the author losing anything reachable: abandoned branches are the part no undo
        // or redo walks to. Clear() would take Ctrl+Z with it.

        /// <summary> Drops every branch the live path cannot reach. Undo and redo are untouched.
        /// Returns how many went. </summary>
        public int DropAbandonedBranches()
        {
            var dropped = 0;
            for (var guard = 0; guard <= Count && TryEvictOldestAbandonedBranch(); guard++)
                dropped++;
            return dropped;
        }

        /// <summary> Drops every branch and every operation, leaving a fresh root. Lanes start over -
        /// this is a different session's history, not the same one trimmed. </summary>
        public void Clear()
        {
            foreach (var node in _all)
            {
                if (node.Operation != null) _operationPool.Release(node.Operation);
                node.Reset();
            }

            _all.Clear();

            _idCounter = 0;
            _laneCounter = 0;
            ForgetLastAdded();

            Root = new OperationNode { Id = _idCounter++, Time = DateTime.Now };
            Current = Root;
            _all.Add(Root);

            _savedNode = Root;
            _savedNodeEvicted = false;

            DroppedBranches = 0;
            IsTruncated = false;
        }

        public void Dispose()
        {
            // Disposed rather than released: the pool may be going down in the same pass, and an
            // operation handed to a dying pool is worse than one simply reset. Same call the buffer
            // this replaced made.
            foreach (var node in _all)
            {
                node.Operation?.Dispose();
                node.Reset();
            }

            _all.Clear();
            _protected.Clear();
            _removed.Clear();
            ForgetLastAdded();
        }

        private void ForgetLastAdded()
        {
            _lastAdded = null;
            _lastAddedPreviousPreferred = null;
            _lastAddedForked = false;
        }

        private OperationNode FindChildOnPathTo(OperationNode target)
        {
            var node = target;
            while (node.Parent != null && node.Parent != Current)
                node = node.Parent;
            return node.Parent == Current ? node : null;
        }

        // Eviction order: the oldest abandoned branch first; only then does the root move forward.
        private void Trim()
        {
            // Bounded rather than `while (Count > Capacity)`: a graph where everything is protected
            // has nothing left to give, and a loop that cannot make progress must not spin.
            for (var guard = 0; IsOverBudget && guard <= Capacity; guard++)
                if (!TryEvictOldestAbandonedBranch() && !TrySlideRoot())
                    return;
        }

        // Two budgets, one eviction order. A ZERO ObjectCapacity short-circuits: a desktop pays no per-node
        // RetainedObjects call on every Add.
        private bool IsOverBudget =>
            Count > Capacity || (ObjectCapacity > 0 && RetainedObjects > ObjectCapacity);

        // A branch goes WHOLE or not at all: a nibbled stump replays but no longer reaches where the author
        // left it. A branch root is OFF the live path with its PARENT on it (a sibling count breaks after the
        // first eviction); `_all` is in creation order, so the first match forked earliest.
        private bool TryEvictOldestAbandonedBranch()
        {
            CollectProtected();

            for (var i = 0; i < _all.Count; i++)
            {
                var node = _all[i];
                if (node.Parent == null || _protected.Contains(node)) continue;
                if (!_protected.Contains(node.Parent)) continue;

                // Detach FIRST: RemoveSubtree does not touch the parent's own child list, and a
                // parent left pointing at a released subtree is a graph that still reports it.
                Detach(node);
                RemoveSubtree(node);
                DroppedBranches++;
                return true;
            }

            return false;
        }

        private bool TrySlideRoot()
        {
            var next = FindChildOnPathFromRootToCurrent();
            if (next == null) return false;

            // Every other subtree off the old root leaves with it (their common ancestor is the forgotten
            // state). Counted: the one eviction the author did not cause by branching.
            foreach (var child in Root.Children)
            {
                if (child == next) continue;

                RemoveSubtree(child);
                DroppedBranches++;
            }

            var oldRoot = Root;
            _all.Remove(oldRoot);
            Forget(oldRoot);

            next.Parent = null;
            if (next.Operation != null)
            {
                _operationPool.Release(next.Operation);
                next.Operation = null;
            }

            next.NameKey = null;
            next.Caption = null;

            Root = next;
            oldRoot.Reset();
            IsTruncated = true;
            return true;
        }

        private OperationNode FindChildOnPathFromRootToCurrent()
        {
            if (Current == Root) return null;

            var node = Current;
            while (node.Parent != null && node.Parent != Root)
                node = node.Parent;
            return node.Parent == Root ? node : null;
        }

        // Gathered first and removed from `_all` in ONE pass. Removing per node is a list scan each
        // time, and a whole branch is now taken at once rather than a node at a time - the depth this
        // recurses is bounded by LevelRules' own object depth long before the capacity is.
        private void RemoveSubtree(OperationNode node)
        {
            _removed.Clear();
            Gather(node);

            foreach (var doomed in _removed)
            {
                Forget(doomed);

                // Reset LAST, never skipped: `Contains` walks Parent to the root, so a cut node still
                // pointing at its parent reads as part of the graph, including to a jump holding it across
                // frames.
                doomed.Reset();
            }

            _all.RemoveAll(_removed.Contains);
            _removed.Clear();
        }

        private void Gather(OperationNode node)
        {
            _removed.Add(node);
            for (var i = 0; i < node.Children.Count; i++)
                Gather(node.Children[i]);
        }

        private void Detach(OperationNode node)
        {
            var parent = node.Parent;
            if (parent == null) return;

            parent.Children.Remove(node);
            if (parent.PreferredChild == node)
                parent.PreferredChild = parent.Children.Count > 0
                    ? parent.Children[^1]
                    : null;
        }

        private void Forget(OperationNode node)
        {
            if (node.Operation != null)
            {
                _operationPool.Release(node.Operation);
                node.Operation = null;
            }

            if (node == _savedNode) _savedNodeEvicted = true;
        }

        private void CollectProtected()
        {
            _protected.Clear();

            for (var node = Current; node != null; node = node.Parent)
                _protected.Add(node);
            for (var node = Current.PreferredChild; node != null; node = node.PreferredChild)
                _protected.Add(node);
        }
    }
}