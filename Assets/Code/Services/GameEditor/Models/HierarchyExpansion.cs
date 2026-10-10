using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    // Stored as a BASE plus its EXCEPTIONS, so "expand all" is one write, not one per object. The set
    // holds only nodes that disagree with the base; Set removes when given the base, a mode move empties it.
    // The mask and the defaults are delegates read every time. Design: Docs/Editor/EDITOR_VIEWS.md.

    /// <summary> Which frame hierarchy rows are unfolded, as a mode plus the nodes that disagree
    /// with what that mode says about their kind. </summary>
    public sealed class HierarchyExpansion
    {
        private readonly HashSet<ObjectId> _exceptions = new();
        private readonly Func<ObjectTypeMask> _partialMask;

        // The state Clear() returns to differs per owner: the hierarchy opens collapsed, the level
        // timeline expanded. A delegate, read only by Clear(): a settings edit applies on the next load.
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

        // The camera and the local player are rows with no ObjectType: they follow "is this mode showing
        // ANYTHING", so Collapse All never visibly misses them.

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