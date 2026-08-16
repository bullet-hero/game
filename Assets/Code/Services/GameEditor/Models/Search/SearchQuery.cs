using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models.Search
{
    // One value describing everything a search asks for, so the palette and a locked picker differ by
    // the CONTENTS of this struct rather than by which code path they take.
    //
    // The Locked* fields are the whole reason a picker can be built on a palette's engine. They do not
    // filter anything themselves - Domains/Origins already do - they record which parts of the filter
    // the author may not change, so the UI draws those chips unremovable and the parser refuses to
    // widen them. Without them, typing "@" inside a Shape picker would silently turn it into an object
    // picker and hand a caller expecting a ShapeId something else entirely.
    //
    // SpanFilter answers both "at this frame" and "in this range": a single frame is a one-frame span,
    // and overlap against it is exactly visibility at that frame. It is INTERNAL - set by a caller,
    // never typed by an author and never drawn as a chip - because it is how a picker narrows global
    // data to the part its own field is about, not a preference about searching.

    /// <summary> Everything one search asks for. </summary>
    public readonly struct SearchQuery
    {
        /// <summary> The text to match, prefix already stripped. Empty means "everything accepted". </summary>
        public readonly string Text;

        public readonly SearchDomainMask Domains;
        public readonly SearchOrigin Origins;
        public readonly SearchTag RequiredTags;
        public readonly SearchTag ExcludedTags;

        /// <summary> Keep only entries overlapping this span. Internal to the caller - never author-typed. </summary>
        public readonly FrameSpan? SpanFilter;

        /// <summary> Drop this object and every descendant of it (an object may not become its own parent). </summary>
        public readonly ObjectId ExcludeSubtreeRoot;

        /// <summary> Domains the author may not widen past. None means the query is free. </summary>
        public readonly SearchDomainMask LockedDomains;

        /// <summary> Origins the author may not widen past. None means the query is free. </summary>
        public readonly SearchOrigin LockedOrigins;

        public SearchQuery(string text, SearchDomainMask domains, SearchOrigin origins = SearchOrigin.Any,
            SearchTag requiredTags = SearchTag.None, SearchTag excludedTags = SearchTag.None,
            FrameSpan? spanFilter = null, ObjectId excludeSubtreeRoot = default,
            SearchDomainMask lockedDomains = SearchDomainMask.None,
            SearchOrigin lockedOrigins = SearchOrigin.None)
        {
            Text = text ?? string.Empty;
            Domains = domains;
            Origins = origins;
            RequiredTags = requiredTags;
            ExcludedTags = excludedTags;
            SpanFilter = spanFilter;
            ExcludeSubtreeRoot = excludeSubtreeRoot;
            LockedDomains = lockedDomains;
            LockedOrigins = lockedOrigins;
        }

        /// <summary> The palette's own starting point - every domain, commands included, no filter. </summary>
        public static SearchQuery Everything(string text = null)
            => new(text, SearchDomainMask.All);

        /// <summary> A picker's starting point - one domain, locked, plus whatever else the caller narrows. </summary>
        public static SearchQuery Locked(SearchDomain domain, string text = null)
            => new(text, domain.ToMask(), lockedDomains: domain.ToMask());

        public SearchQuery WithText(string text)
            => new(text, Domains, Origins, RequiredTags, ExcludedTags, SpanFilter, ExcludeSubtreeRoot,
                LockedDomains, LockedOrigins);

        public SearchQuery WithDomains(SearchDomainMask domains)
            => new(Text, Narrow(domains), Origins, RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, LockedDomains, LockedOrigins);

        public SearchQuery WithOrigins(SearchOrigin origins)
            => new(Text, Domains, Narrow(origins), RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, LockedDomains, LockedOrigins);

        public SearchQuery WithTags(SearchTag required, SearchTag excluded)
            => new(Text, Domains, Origins, required, excluded, SpanFilter, ExcludeSubtreeRoot,
                LockedDomains, LockedOrigins);

        public SearchQuery WithSpanFilter(FrameSpan? spanFilter)
            => new(Text, Domains, Origins, RequiredTags, ExcludedTags, spanFilter, ExcludeSubtreeRoot,
                LockedDomains, LockedOrigins);

        public SearchQuery WithFrameFilter(int frame)
            => WithSpanFilter(new FrameSpan(frame, 1));

        public SearchQuery WithExcludedSubtree(ObjectId root)
            => new(Text, Domains, Origins, RequiredTags, ExcludedTags, SpanFilter, root,
                LockedDomains, LockedOrigins);

        /// <summary> Requested domains clipped to what the lock allows - a lock can only ever narrow. </summary>
        public SearchDomainMask Narrow(SearchDomainMask requested)
            => LockedDomains == SearchDomainMask.None ? requested : requested & LockedDomains;

        /// <summary> Requested origins clipped to what the lock allows - a lock can only ever narrow. </summary>
        public SearchOrigin Narrow(SearchOrigin requested)
            => LockedOrigins == SearchOrigin.None ? requested : requested & LockedOrigins;

        /// <summary> Whether this entry passes every filter except the text match. </summary>
        public bool Accepts(in SearchEntry entry)
        {
            if (!Domains.Accepts(entry.Domain)) return false;
            if (!Origins.Accepts(entry.Origin)) return false;
            if (!entry.Tags.HasAll(RequiredTags)) return false;
            if (!entry.Tags.HasNone(ExcludedTags)) return false;

            // An entry with no place on the timeline is not "at frame 0" - it is outside the question,
            // so a frame filter drops it rather than accidentally keeping every command in the list.
            if (SpanFilter.HasValue && (!entry.HasSpan || !entry.Span.Overlaps(SpanFilter.Value)))
                return false;

            return true;
        }
    }
}
