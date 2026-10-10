using System;

namespace BH.Services.Shared.Search.Models
{
    // Which COLLECTION an entry came from (a locked picker fixes it), not ObjectType: every object is Object
    // Two types, enum and mask: an entry has exactly one domain, a query accepts a set.
    // Marker, Beat, Keyframe are not domains: see Docs/Architecture/SEARCH.md before adding one back.

    /// <summary> Which collection a search result came from. Exactly one per entry. </summary>
    public enum SearchDomain : byte
    {
        None = 0,

        Command,

        Object,
        AudioTrack,

        Shape,
        Texture,
        Font,
        Audio,
        Effect,
        Prefab,
        Theme,
        Ease,

        /// <summary> A way to share a level, a collection or a resource - picked, never searched for. </summary>
        ShareDestination,
    }

    /// <summary> Which domains a query accepts. </summary>
    [Flags]
    public enum SearchDomainMask
    {
        None = 0,

        Command = 1 << 0,

        Object = 1 << 1,
        AudioTrack = 1 << 2,

        Shape = 1 << 3,
        Texture = 1 << 4,
        Font = 1 << 5,
        Audio = 1 << 6,
        Effect = 1 << 7,
        Prefab = 1 << 8,
        Theme = 1 << 9,
        Ease = 1 << 10,

        ShareDestination = 1 << 11,

        /// <summary>
        /// What content search looks through: Object and AudioTrack. The resource domains are not here - a
        /// resource is picked through the field that needs it.
        /// </summary>
        Content = Object | AudioTrack,

        All = Command | Content
              | Shape | Texture | Font | Audio | Effect | Prefab | Theme | Ease | ShareDestination,
    }

    public static class SearchDomainExtensions
    {
        /// <summary> The single-bit mask for one domain, or None for SearchDomain.None. </summary>
        public static SearchDomainMask ToMask(this SearchDomain domain) => domain switch
        {
            SearchDomain.Command => SearchDomainMask.Command,
            SearchDomain.Object => SearchDomainMask.Object,
            SearchDomain.AudioTrack => SearchDomainMask.AudioTrack,
            SearchDomain.Shape => SearchDomainMask.Shape,
            SearchDomain.Texture => SearchDomainMask.Texture,
            SearchDomain.Font => SearchDomainMask.Font,
            SearchDomain.Audio => SearchDomainMask.Audio,
            SearchDomain.Effect => SearchDomainMask.Effect,
            SearchDomain.Prefab => SearchDomainMask.Prefab,
            SearchDomain.Theme => SearchDomainMask.Theme,
            SearchDomain.Ease => SearchDomainMask.Ease,
            SearchDomain.ShareDestination => SearchDomainMask.ShareDestination,
            _ => SearchDomainMask.None,
        };

        /// <summary> Whether a query accepting this mask accepts that domain. </summary>
        public static bool Accepts(this SearchDomainMask mask, SearchDomain domain)
            => (mask & domain.ToMask()) != SearchDomainMask.None;
    }
}
