using System;

namespace BH.Services.Shared.Search.Models
{
    // Whose resource it is: not the COLLECTION (SearchDomain), not the STATE (SearchTag), and not a RANK.
    // Meaningful inside one resource domain only; objects and commands leave None, which a narrowed mask
    // drops.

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