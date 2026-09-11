using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Search.Models
{
    // One row of a search result, and the only shape the generic UI ever sees. A provider fills it
    // while collecting and reads its own Payload back on Activate; nothing in between interprets it.
    //
    // HasSpan is a field rather than "Span is default", because a default(FrameSpan) is NOT a
    // recognisable empty value: FrameSpan stores its duration biased by one so that no illegal value
    // is representable, so the all-zero struct reads back as a legal one-frame span on the
    // timeline's first frame. A
    // domain with no time at all (a command, an ease preset) would otherwise claim to live on the
    // level's first frame and pass an author's frame filter.
    //
    // ORIGIN IS A FILTER AND A LABEL, NEVER A RANK. Game-defined against user-defined once sat in
    // the ranking as a tier and was removed from it; what came back is the axis alone, read by the
    // picker's own chips and by the cell's badge. Order still carries the catalogue position - each
    // provider numbers both of its tiers with one running counter - so an untouched picker opens in
    // exactly the order it always did, and nothing here can reorder it.

    /// <summary> One indexed, searchable thing. </summary>
    public readonly struct SearchEntry
    {
        public readonly SearchDomain Domain;
        public readonly SearchTag Tags;
        public readonly SearchPayload Payload;

        /// <summary> Which kind of level content this is, or None for anything that is not - see SearchContentKind. </summary>
        public readonly SearchContentKind Kind;

        /// <summary> Whose resource this is, or None for anything that is not one - see SearchOrigin. </summary>
        public readonly SearchOrigin Origin;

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
            SearchContentKind kind, SearchOrigin origin, string title, string subtitle,
            FrameSpan span, bool hasSpan, int order)
        {
            Domain = domain;
            Tags = tags;
            Payload = payload;
            Kind = kind;
            Origin = origin;
            Title = title;
            Subtitle = subtitle;
            Span = span;
            HasSpan = hasSpan;
            Order = order;
        }

        /// <summary> An entry with no place on the timeline - a resource, a command, a preset. </summary>
        public static SearchEntry Of(SearchDomain domain, SearchPayload payload,
            string title, string subtitle = null, SearchTag tags = SearchTag.None, int order = 0,
            SearchContentKind kind = SearchContentKind.None,
            SearchOrigin origin = SearchOrigin.None)
            => new(domain, tags, payload, kind, origin, title, subtitle, default, hasSpan: false, order);

        /// <summary> An entry that lives on a stretch of the timeline - an object, a track. </summary>
        public static SearchEntry OfSpanned(SearchDomain domain, SearchPayload payload,
            string title, FrameSpan span, string subtitle = null, SearchTag tags = SearchTag.None,
            int order = 0, SearchContentKind kind = SearchContentKind.None,
            SearchOrigin origin = SearchOrigin.None)
            => new(domain, tags, payload, kind, origin, title, subtitle, span, hasSpan: true, order);

        /// <summary> The same entry with extra tags folded in - for tags resolved per query rather than indexed. </summary>
        public SearchEntry WithTags(SearchTag extra)
            => new(Domain, Tags | extra, Payload, Kind, Origin, Title, Subtitle, Span, HasSpan, Order);
    }
}
