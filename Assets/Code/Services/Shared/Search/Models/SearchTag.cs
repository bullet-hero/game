using System;

namespace BH.Services.Shared.Search.Models
{
    // The STATE axis, orthogonal to domain and origin: anything a provider answers while collecting.
    // A [Flags] mask caps the vocabulary at 32 on purpose: one AND per entry per keystroke, no HashSet each.
    // InFrame is the one tag NOT baked into the index: resolved per query against the playhead.

    /// <summary> State facts about one entry, filterable as a set. </summary>
    [Flags]
    public enum SearchTag
    {
        None = 0,

        /// <summary> A resource nothing in the level references (Core's LevelResourceUsageUtils). </summary>
        Unused = 1 << 0,

        /// <summary> RectObject.Active is off - the object neither draws nor collides. </summary>
        Inactive = 1 << 1,

        /// <summary> A materialized prefab child carrying at least one per-instance override. </summary>
        HasOverrides = 1 << 2,

        /// <summary> A ShapeObject resolved to the opaque render path. </summary>
        Opaque = 1 << 3,

        /// <summary> A ShapeObject resolved to the transparent render path. </summary>
        Transparent = 1 << 4,

        /// <summary> A command whose CanExecute is false right now. </summary>
        Disabled = 1 << 5,

        /// <summary> An object present in the currently simulated frame. Resolved per query, never indexed. </summary>
        InFrame = 1 << 6,

        /// <summary> A placed PrefabObject, as opposed to an ordinary authored object. </summary>
        Placement = 1 << 7,
    }

    public static class SearchTagExtensions
    {
        /// <summary> Whether every tag in <paramref name="required"/> is present in <paramref name="tags"/>. </summary>
        public static bool HasAll(this SearchTag tags, SearchTag required)
            => (tags & required) == required;

        /// <summary> Whether none of the tags in <paramref name="excluded"/> is present in <paramref name="tags"/>. </summary>
        public static bool HasNone(this SearchTag tags, SearchTag excluded)
            => (tags & excluded) == SearchTag.None;
    }
}
