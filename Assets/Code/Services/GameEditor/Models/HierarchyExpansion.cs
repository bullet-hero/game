using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    // STORED AS A BASE PLUS ITS EXCEPTIONS, never as one flag per node, and that is what makes
    // "expand all" a single write rather than one per object - on a level with 19k objects the
    // alternative is a set the size of the tree, rewritten whole by one button. The set therefore
    // holds ONLY nodes that disagree with the base, which is the invariant every mutator below
    // maintains: Set removes rather than stores when the value it is given IS the base, and moving
    // the mode empties the set instead of inverting it.
    //
    // WHAT THE BASE IS came from a bool and is now a MODE resolving to an ObjectTypeMask, so the
    // base answer differs per node's TYPE rather than being one answer for the whole surface. That
    // is the whole point of the middle rung - "everything open except the prefabs" is not expressible
    // as a default plus a bounded set of exceptions, since the exceptions would be every placement
    // in the level and would go stale the moment one more was created.
    //
    // THE MASK IS A DELEGATE, READ EVERY TIME, never a value captured at construction. An author
    // editing it in the settings screen has to see an already-open editor window change with no
    // further press, and resolving on read is what delivers that without anybody remembering to push
    // - the same shape FrameSpanFitMath and LayerMath.GetGlobalLayer take for the same reason.
    //
    // A MOVED MASK INVALIDATES EVERY EXCEPTION of a kind whose bit moved, and this type cannot see
    // that happen. An exception means "this node disagrees with its kind's base"; flip the bit and
    // it silently means the opposite. ExpansionService owns that detection and calls ResetExceptions
    // - the same compare-rather-than-assume it already makes about the sync setting.
    //
    // It is view state and lives for the session only: nothing here is written to a level or to
    // disk (the MASK is a setting, the MODE is not), and the service clears it when a level loads.
    // An id whose object has been deleted simply stays until then - it costs one hash entry and
    // answers nobody, since the tree never asks about a row it does not have.

    /// <summary> Which frame hierarchy rows are unfolded, as a mode plus the nodes that disagree
    /// with what that mode says about their kind. </summary>
    public sealed class HierarchyExpansion
    {
        private readonly HashSet<ObjectId> _exceptions = new();
        private readonly Func<ObjectTypeMask> _partialMask;

        // The state Clear() returns to, which is NOT the same answer for both owners of this type:
        // the hierarchy opens collapsed (a deep tree opened whole is unreadable), the level
        // timeline opens expanded (folding there REMOVES rows the author authored, so the surface
        // has to start by showing all of them).
        //
        // A DELEGATE FOR THE SAME REASON THE MASK IS ONE: both rungs are settings now
        // (GameEditorSettings.Interface.HierarchyExpansion / .TimelineExpansion), so a value
        // captured at construction would answer for whatever the file said when the editor
        // opened. Clear() is the only reader, which is what keeps a mid-session edit from moving
        // a surface under the author: the new rung is taken on the next level load.
        private readonly Func<ExpansionMode> _initialMode;

        public HierarchyExpansion(Func<ObjectTypeMask> partialMask, Func<ExpansionMode> initialMode)
        {
            _partialMask = partialMask;
            _initialMode = initialMode;
            Mode = InitialMode;
        }

        private ExpansionMode InitialMode => _initialMode?.Invoke() ?? ExpansionMode.Collapsed;

        /// <summary> Which rung of the fold button this surface is on. </summary>
        public ExpansionMode Mode { get; private set; }

        /// <summary> The kinds this mode shows unfolded, as of right now. </summary>
        public ObjectTypeMask EffectiveMask => Mode switch
        {
            ExpansionMode.Expanded => ObjectTypeMask.All,
            ExpansionMode.Collapsed => ObjectTypeMask.None,
            _ => _partialMask?.Invoke() ?? ObjectTypeMask.None,
        };

        /// <summary> The nodes that disagree with what <see cref="Mode"/> says about their kind -
        /// every one of them, and nothing else. </summary>
        public IReadOnlyCollection<ObjectId> Exceptions => _exceptions;

        public int ExceptionCount => _exceptions.Count;

        /// <summary> What a node of this kind that nobody has touched answers. </summary>
        public bool IsExpandedByDefault(ObjectType type) => EffectiveMask.Has(type);

        // THE CAMERA AND THE LOCAL PLAYER ARE ROWS WITH NO ObjectType, and the mask says nothing
        // about them - they are not level objects and never will be. They follow "is this mode
        // showing ANYTHING", because the alternative is a Collapse All that visibly misses two rows,
        // and a mode that does not reach every row is not a mode.

        /// <summary> Same, for a row that is not an authored object at all. </summary>
        public bool IsExpandedByDefault() => EffectiveMask != ObjectTypeMask.None;

        public bool IsExpanded(ObjectId objectId, ObjectType type)
            => IsExpandedByDefault(type) ^ _exceptions.Contains(objectId);

        public bool IsExpanded(ObjectId objectId)
            => IsExpandedByDefault() ^ _exceptions.Contains(objectId);

        public void Set(ObjectId objectId, ObjectType type, bool expanded)
            => Store(objectId, expanded, IsExpandedByDefault(type));

        public void Set(ObjectId objectId, bool expanded)
            => Store(objectId, expanded, IsExpandedByDefault());

        /// <summary> Moves to a rung, forgetting every node that disagreed with the last one. </summary>
        public void SetMode(ExpansionMode mode)
        {
            Mode = mode;
            _exceptions.Clear();
        }

        /// <summary> One press of the fold button. </summary>
        public void Cycle() => SetMode(Mode.Next());

        public void ExpandAll() => SetMode(ExpansionMode.Expanded);

        public void CollapseAll() => SetMode(ExpansionMode.Collapsed);

        /// <summary> Back to a fresh level's state - this instance's own rung, nothing
        /// remembered. </summary>
        public void Clear() => SetMode(InitialMode);

        /// <summary> Drops every exception and stays on the current rung. What a moved mask runs,
        /// since an exception recorded against a bit that has since flipped now means the opposite
        /// of what it was written to mean. </summary>
        public void ResetExceptions() => _exceptions.Clear();

        private void Store(ObjectId objectId, bool expanded, bool byDefault)
        {
            if (expanded == byDefault) _exceptions.Remove(objectId);
            else _exceptions.Add(objectId);
        }
    }
}