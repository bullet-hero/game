using System;

namespace BH.Services.GameEditor.Models.Search
{
    // Tags are the third filter axis, orthogonal to domain and origin: a domain says which collection
    // an entry came from, an origin says who wrote it, a tag says something about its current STATE.
    // That difference decides what may be a tag at all - anything a provider can answer while
    // collecting, from data it already reads.
    //
    // A [Flags] mask rather than a string set, and that caps the vocabulary at 32. It is the right
    // trade here: a level can hold LevelRules.MaxObjects (262 144) entries, so a per-entry
    // HashSet<string> is 262k allocations plus a hash lookup per filtered entry per keystroke, while
    // a mask is one AND. A tag nobody can express as a bit is a sign it wanted to be a domain.
    //
    // InFrame is the one tag NOT baked into the index - see SearchIndexService, it is resolved per
    // query against the current playhead, since baking it would invalidate the whole index every tick
    // of playback.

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
