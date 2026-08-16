namespace BH.Services.GameEditor.Models.Search
{
    // The prefix table lives here, in ONE place, and providers read their own prefix out of it rather
    // than declaring it themselves. A provider-declared prefix would be a second source for the same
    // fact: the parser has to turn a typed character into a domain mask, so it needs the table
    // anyway, and two tables that must agree eventually do not.
    //
    // A prefix is a MODE, not a filter chip: it replaces the accepted domains outright rather than
    // adding to them, which is what makes ">" mean "commands only" instead of "commands too".

    /// <summary> Which leading character selects which domains. </summary>
    public static class SearchPrefixes
    {
        public const char Command = '>';
        public const char Object = '@';
        public const char Resource = '#';
        public const char Frame = ':';

        /// <summary>Every resource-shaped domain - what '#' selects.</summary>
        public const SearchDomainMask Resources = SearchDomainMask.Shape | SearchDomainMask.Texture
            | SearchDomainMask.Font | SearchDomainMask.Audio | SearchDomainMask.Effect
            | SearchDomainMask.Prefab | SearchDomainMask.Theme | SearchDomainMask.Ease;

        /// <summary>Everything living on the timeline - what '@' selects alongside objects.</summary>
        public const SearchDomainMask Timeline = SearchDomainMask.Object | SearchDomainMask.Keyframe
            | SearchDomainMask.Marker | SearchDomainMask.Beat | SearchDomainMask.AudioTrack;

        /// <summary> The domains a leading <paramref name="prefix"/> selects, or None if it selects nothing. </summary>
        public static SearchDomainMask ToDomains(char prefix) => prefix switch
        {
            Command => SearchDomainMask.Command,
            Object => Timeline,
            Resource => Resources,
            _ => SearchDomainMask.None,
        };

        /// <summary> The prefix that reaches <paramref name="domain"/>, or '\0' if none does. </summary>
        public static char ForDomain(SearchDomain domain)
        {
            var mask = domain.ToMask();
            if ((mask & SearchDomainMask.Command) != SearchDomainMask.None) return Command;
            if ((mask & Timeline) != SearchDomainMask.None) return Object;
            if ((mask & Resources) != SearchDomainMask.None) return Resource;
            return '\0';
        }
    }
}
