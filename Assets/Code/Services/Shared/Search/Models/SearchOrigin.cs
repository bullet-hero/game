using System;

namespace BH.Services.Shared.Search.Models
{
    // The fourth filter axis, and the one that has to say what it is NOT, since three neighbours are
    // close enough to be mistaken for it. It is not the COLLECTION an entry came from (SearchDomain,
    // which a picker locks), not the STATE it is in (SearchTag, which a provider answers while
    // collecting), and above all not a RANK - SearchEntry.Order carries the catalogue position, and
    // every provider still numbers both of its tiers with one running counter so an untouched picker
    // opens exactly as it did. This axis answers one question only: whose resource is this, the
    // game's or this level's.
    //
    // It is therefore meaningful INSIDE ONE RESOURCE DOMAIN and nowhere else. An object, an audio
    // track and a command are all authored by whoever opened the editor, so they leave it None - and
    // a narrowed mask drops a None entry rather than keeping it, the same rule SearchContentKind and
    // SearchQuery.SpanFilter already apply: a thing with no answer is outside the question.
    //
    // Two values rather than an open list: the format has exactly two id ranges, and a third tier
    // (a device-wide library, say) would be a fact about where a resource CAME FROM before it was
    // added, which is not what a level's own dictionary can answer.

    /// <summary> Whose resource one entry is. Exactly one per entry, None for anything that is not a resource. </summary>
    public enum SearchOrigin : byte
    {
        None = 0,

        /// <summary> A preset the game ships - a built-in shape, ease, font, audio clip, effect or theme. </summary>
        Game,

        /// <summary> Something authored in the open level, living in its own Resources dictionaries. </summary>
        Level,

        /// <summary> Something in this device's own library, not in the level yet - picking it imports it. </summary>
        Library,
    }

    /// <summary> Which origins a query accepts. </summary>
    [Flags]
    public enum SearchOriginMask
    {
        None = 0,

        Game = 1 << 0,
        Level = 1 << 1,
        Library = 1 << 2,

        All = Game | Level | Library,
    }

    public static class SearchOriginExtensions
    {
        /// <summary> The single-bit mask for one origin, or None for SearchOrigin.None. </summary>
        public static SearchOriginMask ToMask(this SearchOrigin origin) => origin switch
        {
            SearchOrigin.Game => SearchOriginMask.Game,
            SearchOrigin.Level => SearchOriginMask.Level,
            SearchOrigin.Library => SearchOriginMask.Library,
            _ => SearchOriginMask.None,
        };

        /// <summary> Whether a query accepting this mask accepts that origin. </summary>
        public static bool Accepts(this SearchOriginMask mask, SearchOrigin origin)
            => (mask & origin.ToMask()) != SearchOriginMask.None;

        /// <summary> What this origin is called on a filter chip and on a cell's badge, or null for None. </summary>
        public static string GetLabel(this SearchOrigin origin) => origin switch
        {
            SearchOrigin.Game => "Game",
            SearchOrigin.Level => "Level",
            SearchOrigin.Library => "Library",
            _ => null,
        };
    }
}