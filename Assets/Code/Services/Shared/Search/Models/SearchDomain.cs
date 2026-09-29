using System;

namespace BH.Services.Shared.Search.Models
{
    // A domain is "what kind of thing this result is", and it is deliberately NOT the same axis as
    // ObjectType: every Rect/Shape/Text/Effect/Prefab object lives in Object, because the picker that
    // asks for one asks for an object, not for a subtype. What separates the domains is which
    // COLLECTION the entry was collected from, since that is what a locked picker fixes. The question
    // ObjectType would have answered is SearchContentKind, a separate axis - see that file.
    //
    // The enum and the mask are kept as two types rather than one [Flags] enum used for both: an
    // entry belongs to exactly one domain (a value), a query accepts several (a set), and collapsing
    // them makes "SearchDomain.Shape | SearchDomain.Theme" assignable to an entry's own field.
    //
    // THREE DOMAINS WERE REMOVED AND SHOULD NOT COME BACK AS DOMAINS. Marker and Beat were reachable
    // only from the mixed palette that no longer exists, and both are already navigable on the ruler
    // they live on. Keyframe never had a source at all: a keyframe's identity is a track plus a frame,
    // which SearchPayload's one int or one Guid cannot carry - a real gap, and one that has to be
    // solved in the payload before a domain for it means anything.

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
        /// What content search looks through: the things an author placed on the timeline. The eight
        /// resource domains are NOT here - a resource is picked through the field that needs it, by a
        /// picker that knows what it is filling, and "find a shape" answered with "here is the Level
        /// Settings tab it lives on" was never what the author asked for.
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
