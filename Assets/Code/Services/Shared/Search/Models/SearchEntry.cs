using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Search.Models
{
    // A row of a result, the only shape the generic UI sees. HasSpan is a field, not "Span is default":
    // default(FrameSpan) is a legal one-frame span on frame 1 and would pass a frame filter.
    // Origin is a filter and a label, never a rank: Docs/Architecture/SEARCH.md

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
        /// Position in its own domain's catalogue; orders rows a query cannot tell apart, never rows of
        /// another domain (SearchService.IsBetter). Zero falls back to the name.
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
