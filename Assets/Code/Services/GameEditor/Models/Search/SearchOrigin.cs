using System;

namespace BH.Services.GameEditor.Models.Search
{
    // This is the axis the nine old pickers already had, hardcoded as two sibling containers
    // ("*-gamedefined-grid" / "*-userdefined-grid") with a header each. Turning it into a value is
    // what lets one generic modal keep that split without knowing which resource it is showing, and
    // what lets the palette say "only my own content" across every domain at once.
    //
    // A [Flags] enum rather than a bool because a query filters on a SET (either, or both, which is
    // the default), while an entry carries exactly one bit. Nothing may set both on an entry.

    /// <summary> Who authored the thing a result points at. </summary>
    [Flags]
    public enum SearchOrigin : byte
    {
        None = 0,

        /// <summary> Shipped with the game - presets, built-in shapes, built-in themes, commands. </summary>
        Game = 1 << 0,

        /// <summary> Authored inside the open level, or by the author on this device. </summary>
        User = 1 << 1,

        Any = Game | User,
    }

    public static class SearchOriginExtensions
    {
        /// <summary> Whether a query accepting this mask accepts that origin. </summary>
        public static bool Accepts(this SearchOrigin mask, SearchOrigin origin)
            => (mask & origin) != SearchOrigin.None;
    }
}
