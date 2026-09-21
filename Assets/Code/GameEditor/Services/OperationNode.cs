using System;
using System.Collections.Generic;
using BH.GameEditor.Base;

namespace BH.GameEditor.Services
{
    // A NODE OUTLIVES ITS OPERATION'S NAME, which is why NameKey is copied here rather than read off
    // Operation on demand. Eviction releases an operation into the pool, and the pool's release hook
    // runs Reset() - a row still on screen would then be labelled by an instance that has been rented
    // out to something else entirely. The key is a constant per operation TYPE, so copying it costs
    // one reference and makes the row independent of what happens to the instance.

    /// <summary> One applied operation in <see cref="OperationGraph"/>, plus where it sits. </summary>
    public sealed class OperationNode
    {
        /// <summary> Creation order, monotonic within a session. Also the newest-first sort key the
        /// history tab draws rows by. </summary>
        public int Id { get; internal set; }

        /// <summary> The state this operation was applied ON TOP of; null on the root alone. </summary>
        public OperationNode Parent { get; internal set; }

        /// <summary> Every operation applied from this state, in creation order. More than one means
        /// this node is a fork. </summary>
        public List<OperationNode> Children { get; } = new(1);

        /// <summary> Which child a Redo from here takes - the branch most recently left or created,
        /// which is what reproduces the pre-graph redo stack exactly. </summary>
        public OperationNode PreferredChild { get; internal set; }

        /// <summary> The operation itself, live and replayable; null on the root. </summary>
        public LevelEditorOperation Operation { get; internal set; }

        /// <summary> <see cref="LevelEditorOperation.OperationNameKey"/>, copied - see the header. </summary>
        public string NameKey { get; internal set; }

        /// <summary> <see cref="LevelEditorOperation.Describe"/>'s answer, taken once right after
        /// the first Redo and copied here for the same reason <see cref="NameKey"/> is: the
        /// operation behind it is pooled and Reset on eviction. Null when there was nothing to
        /// add beyond the name. </summary>
        public string Details { get; internal set; }

        /// <summary> Wall clock at the moment it was applied. </summary>
        public DateTime Time { get; internal set; }

        /// <summary> The column this node draws in. Assigned once, never reused or compacted - lane 0
        /// is the first chain ever built off the root, i.e. the main branch. </summary>
        public int Lane { get; internal set; }

        /// <summary> Distance from the ORIGINAL root, not from the current one. Absolute, so it stays
        /// comparable across a root slide; only differences are ever read. </summary>
        public int Depth { get; internal set; }

        /// <summary> True while this node is the whole graph's starting point. </summary>
        public bool IsRoot => Parent == null;

        internal void Reset()
        {
            Parent = null;
            Children.Clear();
            PreferredChild = null;
            Operation = null;
            NameKey = null;
            Details = null;
            Time = default;
            Lane = 0;
            Depth = 0;
        }
    }
}
