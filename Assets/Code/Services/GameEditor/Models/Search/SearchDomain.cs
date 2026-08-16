using System;

namespace BH.Services.GameEditor.Models.Search
{
    // A domain is "what kind of thing this result is", and it is deliberately NOT the same axis as
    // ObjectType: every Rect/Shape/Text/Effect/Prefab object lives in Object, because the picker that
    // asks for one asks for an object, not for a subtype. What separates the domains is which
    // COLLECTION the entry was collected from, since that is what a locked picker fixes and what a
    // prefix selects.
    //
    // The enum and the mask are kept as two types rather than one [Flags] enum used for both: an
    // entry belongs to exactly one domain (a value), a query accepts several (a set), and collapsing
    // them makes "SearchDomain.Shape | SearchDomain.Theme" assignable to an entry's own field.

    /// <summary> Which collection a search result came from. Exactly one per entry. </summary>
    public enum SearchDomain : byte
    {
        None = 0,

        Command,

        Object,
        Keyframe,
        Marker,
        Beat,
        AudioTrack,

        Shape,
        Texture,
        Font,
        Audio,
        Effect,
        Prefab,
        Theme,
        Ease,
    }

    /// <summary> Which domains a query accepts. </summary>
    [Flags]
    public enum SearchDomainMask
    {
        None = 0,

        Command = 1 << 0,

        Object = 1 << 1,
        Keyframe = 1 << 2,
        Marker = 1 << 3,
        Beat = 1 << 4,
        AudioTrack = 1 << 5,

        Shape = 1 << 6,
        Texture = 1 << 7,
        Font = 1 << 8,
        Audio = 1 << 9,
        Effect = 1 << 10,
        Prefab = 1 << 11,
        Theme = 1 << 12,
        Ease = 1 << 13,

        /// <summary> Everything the level itself contains - what the palette searches by default. </summary>
        Content = Object | Keyframe | Marker | Beat | AudioTrack
                  | Shape | Texture | Font | Audio | Effect | Prefab | Theme | Ease,

        All = Command | Content,
    }

    public static class SearchDomainExtensions
    {
        /// <summary> The single-bit mask for one domain, or None for SearchDomain.None. </summary>
        public static SearchDomainMask ToMask(this SearchDomain domain) => domain switch
        {
            SearchDomain.Command => SearchDomainMask.Command,
            SearchDomain.Object => SearchDomainMask.Object,
            SearchDomain.Keyframe => SearchDomainMask.Keyframe,
            SearchDomain.Marker => SearchDomainMask.Marker,
            SearchDomain.Beat => SearchDomainMask.Beat,
            SearchDomain.AudioTrack => SearchDomainMask.AudioTrack,
            SearchDomain.Shape => SearchDomainMask.Shape,
            SearchDomain.Texture => SearchDomainMask.Texture,
            SearchDomain.Font => SearchDomainMask.Font,
            SearchDomain.Audio => SearchDomainMask.Audio,
            SearchDomain.Effect => SearchDomainMask.Effect,
            SearchDomain.Prefab => SearchDomainMask.Prefab,
            SearchDomain.Theme => SearchDomainMask.Theme,
            SearchDomain.Ease => SearchDomainMask.Ease,
            _ => SearchDomainMask.None,
        };

        /// <summary> Whether a query accepting this mask accepts that domain. </summary>
        public static bool Accepts(this SearchDomainMask mask, SearchDomain domain)
            => (mask & domain.ToMask()) != SearchDomainMask.None;
    }
}
