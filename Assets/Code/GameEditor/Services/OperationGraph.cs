using System;
using System.Collections.Generic;
using BH.GameEditor.Base;

namespace BH.GameEditor.Services
{
    // WHY A TREE REPLACED TWO RING BUFFERS. Undo/redo used to be an undo stack and a redo stack, and
    // pushing a new operation after an undo DESTROYED the redo tail: it was released into
    // OperationPool, whose release hook runs Reset(), so the abandoned branch was gone as data rather
    // than merely unreachable. `OperationBuffer.Add` carried the note asking for this. Keeping a branch means being able to replay it, which means
    // holding live operations - so the graph, not the buffers, has to OWN them. One owner, one
    // capacity: an operation is released here and nowhere else.
    //
    // WHAT DID NOT CHANGE is the felt behaviour of Ctrl+Z / Ctrl+Y. `PreferredChild` is the branch
    // most recently left (by an Undo) or created (by an Add), and Redo follows it - which is exactly
    // what a redo stack answered. A second branch is invisible until the author opens the history
    // tab, and no shortcut can wander into one by accident.
    //
    // LANES ARE ASSIGNED ONCE AND NEVER COMPACTED. A branch keeps its column for the whole session
    // even after every node in it is evicted, so the graph never reshuffles under the reader - the
    // one property that makes a history drawing legible across two glances. Lane 0 is the first
    // chain built off the root, so the main line is always the leftmost.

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

        /// <summary> How many nodes the graph holds before it starts evicting. </summary>
        public int Capacity { get; }

        // THE SECOND BUDGET, AND THE ONE THAT ACTUALLY BOUNDS MEMORY. Capacity counts nodes, and a
        // node costs whatever its operation cached - one "select all and delete" on a fifty-thousand
        // object level is ONE node holding fifty thousand RectObjects, so a history reporting 3/512
        // can be holding gigabytes. See LevelEditorOperation.RetainedObjects for why the unit is
        // objects rather than bytes.
        //
        // IT IS A CEILING ON ACCUMULATION, NOT ON ONE EDIT. The live path is protected, so a single
        // operation heavier than the whole budget is kept - Trim finds nothing it may drop and stops,
        // which is the same "nothing left to give" case a fully protected graph already had. What it
        // prevents is the TENTH such edit still being held alongside the first nine.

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

        // RECOMPUTED, NEVER ACCUMULATED, and that is forced rather than chosen: LevelEditor.Execute
        // calls Add BEFORE Redo, so at the moment a node enters the graph its operation has cached
        // nothing at all and a total sampled there would read zero for exactly the deletes this
        // budget exists to catch. The consequence is that the budget is enforced on the NEXT edit
        // rather than on the one being applied, which costs nothing - the node just added is Current
        // and therefore protected from eviction either way.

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

        // A LOSS TO THE CAPACITY IS NEVER SILENT, and these two are why. Everything else here is an
        // invariant the graph can keep on its own; this is the one thing it cannot - the budget is
        // finite, so a long enough session WILL drop work the author asked to keep, and a branch that
        // vanishes with nothing said reads as the feature having lost it rather than as a limit being
        // reached. The History tab shows both.

        /// <summary> How many whole branches the capacity has taken this session. </summary>
        public int DroppedBranches { get; private set; }

        /// <summary> True once the root has moved forward - the history no longer starts at the
        /// level being opened, and its first row must not claim it does. </summary>
        public bool IsTruncated { get; private set; }

        // EXACT, WHERE THE RING BUFFER COULD ONLY GUESS. The old pair of fields
        // (_dirtyUndoCountCached + _dirtyBranchChanged) existed because a stack depth cannot express
        // "am I back where I saved" - two different states can share a depth, and once the buffer was
        // full the depth stopped moving at all. A node is an identity, so the question is one
        // comparison. An evicted checkpoint is dirty forever: the state it named can no longer be
        // reached, so claiming the file matches it would be a lie.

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

        // A NEW BRANCH IS A NODE ADDED ONTO A NODE THAT ALREADY HAS CHILDREN, and that is the whole
        // fork detection - there is no separate "the author undid something" state to track. Adding
        // onto a leaf continues that leaf's lane; adding onto a fork takes the next lane number,
        // which is never handed out twice.

        /// <summary> Records an operation applied from the current state and steps onto it. </summary>
        public OperationNode Add(LevelEditorOperation operation)
        {
            var forking = Current.Children.Count > 0;

            var node = new OperationNode
            {
                Id = _idCounter++,
                Parent = Current,
                Operation = operation,
                NameKey = operation?.OperationNameKey,
                Time = DateTime.Now,
                Lane = forking ? ++_laneCounter : Current.Lane,
                Depth = Current.Depth + 1,
            };

            Current.Children.Add(node);
            Current.PreferredChild = node;
            Current = node;
            _all.Add(node);

            Trim();
            return node;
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
            return true;
        }

        // ONE STEP AT A TIME, AND THE DIRECTION IS RE-DERIVED PER STEP RATHER THAN PLANNED ONCE. A
        // jump is applied across frames so the author can watch it, which means the graph can be
        // asked to Trim (and therefore to evict) in between - a materialised list of nodes taken up
        // front could name one that no longer exists. Re-deriving costs a walk of the tree's depth,
        // bounded by the capacity, and is what makes a cancelled jump an ordinary position rather
        // than a half-state.

        /// <summary> Moves one operation toward <paramref name="target"/>. False once there, or when
        /// the target is no longer reachable. </summary>
        public bool TryStepToward(OperationNode target, out LevelEditorOperation operation, out bool isUndo)
        {
            operation = null;
            isUndo = false;

            if (target == null || target == Current || !Contains(target)) return false;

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

        // WHAT CAN GO WITHOUT THE AUTHOR LOSING ANYTHING THEY CAN STILL REACH. Under memory pressure
        // the history is the largest thing the editor holds that is not the level itself, and Clear()
        // is the wrong answer to that: it takes Ctrl+Z with it, which is work the author still owns.
        // An abandoned branch is the one part of the tree that no undo and no redo can walk to - only
        // a jump from the History tab can - so dropping those is the whole of the "drop what you can
        // afford" budget, and it is already what Trim reaches for first.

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
        }

        private OperationNode FindChildOnPathTo(OperationNode target)
        {
            var node = target;
            while (node.Parent != null && node.Parent != Current)
                node = node.Parent;
            return node.Parent == Current ? node : null;
        }

        // EVICTION IN TWO STEPS, AND THE ORDER IS THE POINT. An abandoned branch is the cheapest
        // thing to lose and the least likely to be missed, so its oldest tip goes first; the line the
        // author is standing on, and the one Ctrl+Y would walk into, are the last things to go.
        // Only when nothing is left to drop does the root itself move forward, which is the ring
        // buffer's own "forget the oldest edit" - it just could not say that about a branch.
        private void Trim()
        {
            // Bounded rather than `while (Count > Capacity)`: a graph where everything is protected
            // has nothing left to give, and a loop that cannot make progress must not spin.
            for (var guard = 0; IsOverBudget && guard <= Capacity; guard++)
                if (!TryEvictOldestAbandonedBranch() && !TrySlideRoot())
                    return;
        }

        // Two budgets, one eviction order. Which one is over does not change WHAT goes - the oldest
        // abandoned branch is still the cheapest thing to lose whether the graph ran out of nodes or
        // out of objects - so this is a condition rather than two paths, and DroppedBranches stays
        // one number the History tab can keep reporting unchanged.
        //
        // A ZERO ObjectCapacity SHORT-CIRCUITS, and not only to honour "no limit": it is what a
        // desktop resolves to, so the RetainedObjects walk - one virtual call per node on every Add -
        // is not paid at all by the platform that opted out of the ceiling.
        private bool IsOverBudget =>
            Count > Capacity || (ObjectCapacity > 0 && RetainedObjects > ObjectCapacity);

        // A BRANCH GOES WHOLE OR NOT AT ALL, and that is a correctness rule rather than tidiness.
        // Dropping the oldest loose LEAF - which this replaced - eats a kept branch from its tip
        // backwards, so a five-operation branch first loses the fifth operation, then the fourth. The
        // stump that survives is still replayable and is still drawn, but it no longer reaches the
        // state the author left it in, which is the one thing keeping branches was for. A branch that
        // cannot be kept intact is more honestly gone.
        //
        // "An abandoned branch root" is a node OFF the live path whose PARENT is ON it - that is the
        // point where a line leaves the path, so its subtree is exactly one whole branch. Testing it
        // that way rather than counting siblings is what keeps it correct after the first eviction:
        // a fork with two abandoned branches drops to one child, and a sibling count would then stop
        // recognising the survivor as a branch at all.
        //
        // `_all` is in creation order, so the first match is the branch that forked EARLIEST.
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

            // Every other subtree hanging off the old root leaves with it - they are branches whose
            // common ancestor is exactly the state being forgotten, so nothing below them can be
            // reached any more either. Counted, because this is the one eviction the author cannot
            // have caused by branching: it happens when the LINE alone outgrows the budget.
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

                // Reset LAST, and never skipped: `Contains` answers by walking Parent up to the root,
                // so a node cut out of `_all` while still POINTING at its parent goes on reading as
                // part of the graph - including to a jump holding it across frames, which would then
                // walk toward something that is not there any more.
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