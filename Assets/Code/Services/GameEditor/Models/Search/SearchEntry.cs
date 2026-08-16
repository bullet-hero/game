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

    /// <summary> One indexed, searchable thing. </summary>
    public readonly struct SearchEntry
    {
        public readonly SearchDomain Domain;
        public readonly SearchOrigin Origin;
        public readonly SearchTag Tags;
        public readonly SearchPayload Payload;

        /// <summary> What the query text is matched against. </summary>
        public readonly string Title;

        /// <summary> Secondary line - an id, a type, a frame range. Never matched against. </summary>
        public readonly string Subtitle;

        public readonly FrameSpan Span;
        public readonly bool HasSpan;

        private SearchEntry(SearchDomain domain, SearchOrigin origin, SearchTag tags,
            SearchPayload payload, string title, string subtitle, FrameSpan span, bool hasSpan)
        {
            Domain = domain;
            Origin = origin;
            Tags = tags;
            Payload = payload;
            Title = title;
            Subtitle = subtitle;
            Span = span;
            HasSpan = hasSpan;
        }

        /// <summary> An entry with no place on the timeline - a resource, a command, a preset. </summary>
        public static SearchEntry Of(SearchDomain domain, SearchOrigin origin, SearchPayload payload,
            string title, string subtitle = null, SearchTag tags = SearchTag.None)
            => new(domain, origin, tags, payload, title, subtitle, default, hasSpan: false);

        /// <summary> An entry that lives on a stretch of the timeline - an object, a track, a segment. </summary>
        public static SearchEntry OfSpanned(SearchDomain domain, SearchOrigin origin, SearchPayload payload,
            string title, FrameSpan span, string subtitle = null, SearchTag tags = SearchTag.None)
            => new(domain, origin, tags, payload, title, subtitle, span, hasSpan: true);

        /// <summary> The same entry with extra tags folded in - for tags resolved per query rather than indexed. </summary>
        public SearchEntry WithTags(SearchTag extra)
            => new(Domain, Origin, Tags | extra, Payload, Title, Subtitle, Span, HasSpan);
    }
}
