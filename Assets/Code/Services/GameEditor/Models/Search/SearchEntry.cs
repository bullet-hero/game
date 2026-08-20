using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models.Search
{
    // One row of a search result, and the only shape the generic UI ever sees. A provider fills it
    // while collecting and reads its own Payload back on Activate; nothing in between interprets it.
    //
    // HasSpan is a field rather than "Span is default", because a default(FrameSpan) is NOT a
    // recognisable empty value: FrameSpan stores its duration biased by one so that no illegal value
    // is representable, so the all-zero struct reads back as a legal one-frame span at frame 0. A
    // domain with no time at all (a command, an ease preset) would otherwise claim to live on the
    // level's first frame and pass an author's frame filter.
    //
    // THERE IS NO ORIGIN FIELD, and the axis it carried is gone rather than moved. Game-defined
    // against user-defined only ever separated RESOURCES, which no palette searches any more; inside
    // a picker it split one collection into two sections whose ordering is now carried by Order,
    // where it belongs - a catalogue position is a fact about one collection, which is exactly what
    // that tiebreak was standing in for.

    /// <summary> One indexed, searchable thing. </summary>
    public readonly struct SearchEntry
    {
        public readonly SearchDomain Domain;
        public readonly SearchTag Tags;
        public readonly SearchPayload Payload;

        /// <summary> Which kind of level content this is, or None for anything that is not - see SearchContentKind. </summary>
        public readonly SearchContentKind Kind;

        /// <summary> What the query text is matched against. </summary>
        public readonly string Title;

        /// <summary> Secondary line - an id, a type, a frame range. Never matched against. </summary>
        public readonly string Subtitle;

        public readonly FrameSpan Span;
        public readonly bool HasSpan;

        /// <summary>
        /// Where this entry sits in its own domain's catalogue, and nothing else - it orders rows
        /// that a query cannot tell apart, never rows of another domain (see SearchService.IsBetter).
        /// A domain whose entries have no order of their own leaves it at zero and falls back to the
        /// name, which is what every domain did before this existed.
        /// </summary>
        public readonly int Order;

        private SearchEntry(SearchDomain domain, SearchTag tags, SearchPayload payload,
            SearchContentKind kind, string title, string subtitle, FrameSpan span, bool hasSpan,
            int order)
        {
            Domain = domain;
            Tags = tags;
            Payload = payload;
            Kind = kind;
            Title = title;
            Subtitle = subtitle;
            Span = span;
            HasSpan = hasSpan;
            Order = order;
        }

        /// <summary> An entry with no place on the timeline - a resource, a command, a preset. </summary>
        public static SearchEntry Of(SearchDomain domain, SearchPayload payload,
            string title, string subtitle = null, SearchTag tags = SearchTag.None, int order = 0,
            SearchContentKind kind = SearchContentKind.None)
            => new(domain, tags, payload, kind, title, subtitle, default, hasSpan: false, order);

        /// <summary> An entry that lives on a stretch of the timeline - an object, a track. </summary>
        public static SearchEntry OfSpanned(SearchDomain domain, SearchPayload payload,
            string title, FrameSpan span, string subtitle = null, SearchTag tags = SearchTag.None,
            int order = 0, SearchContentKind kind = SearchContentKind.None)
            => new(domain, tags, payload, kind, title, subtitle, span, hasSpan: true, order);

        /// <summary> The same entry with extra tags folded in - for tags resolved per query rather than indexed. </summary>
        public SearchEntry WithTags(SearchTag extra)
            => new(Domain, Tags | extra, Payload, Kind, Title, Subtitle, Span, HasSpan, Order);
    }
}
