using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    // STORED AS A DEFAULT PLUS ITS EXCEPTIONS, never as one flag per node, and that is what makes
    // "expand all" a single write rather than one per object - on a level with 19k objects the
    // alternative is a set the size of the tree, rewritten whole by one button. The set therefore
    // holds ONLY nodes that disagree with the current default, which is the invariant every mutator
    // below maintains: Set removes rather than stores when the value it is given IS the default, and
    // flipping the default empties the set instead of inverting it.
    //
    // It is view state and lives for the session only: nothing here is written to a level, to
    // settings or to disk, and FrameHierarchyView clears it when a level loads. An id whose object
    // has been deleted simply stays until then - it costs one hash entry and answers nobody, since
    // the tree never asks about a row it does not have.

    /// <summary> Which frame hierarchy rows are unfolded, as a default plus the nodes that
    /// disagree with it. </summary>
    public sealed class HierarchyExpansion
    {
        private readonly HashSet<ObjectId> _exceptions = new();

        // The state Clear() returns to, which is NOT the same answer for both owners of this type:
        // the hierarchy opens collapsed (a deep tree opened whole is unreadable), the level
        // timeline opens expanded (folding there REMOVES rows the author authored, so the surface
        // has to start by showing all of them). Stored rather than hardcoded in Clear so that
        // "back to a fresh level" means one thing per instance instead of per caller.
        private readonly bool _initialDefault;

        public HierarchyExpansion(bool defaultExpanded = false)
        {
            _initialDefault = defaultExpanded;
            DefaultExpanded = defaultExpanded;
        }

        /// <summary> What a node nobody has touched answers. </summary>
        public bool DefaultExpanded { get; private set; }

        /// <summary> The nodes that disagree with <see cref="DefaultExpanded"/> - every one of them,
        /// and nothing else. </summary>
        public IReadOnlyCollection<ObjectId> Exceptions => _exceptions;

        public int ExceptionCount => _exceptions.Count;

        public bool IsExpanded(ObjectId objectId) => DefaultExpanded ^ _exceptions.Contains(objectId);

        public void Set(ObjectId objectId, bool expanded)
        {
            if (expanded == DefaultExpanded) _exceptions.Remove(objectId);
            else _exceptions.Add(objectId);
        }

        public void ExpandAll() => SetDefault(true);

        public void CollapseAll() => SetDefault(false);

        /// <summary> Back to a fresh level's state - this instance's own default, nothing
        /// remembered. </summary>
        public void Clear() => SetDefault(_initialDefault);

        private void SetDefault(bool expanded)
        {
            DefaultExpanded = expanded;
            _exceptions.Clear();
        }
    }
}