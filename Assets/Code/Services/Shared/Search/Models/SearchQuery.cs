using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Search.Models
{
    // One value describing everything a search asks for, so a palette mode and a locked picker differ
    // by the CONTENTS of this struct rather than by which code path they take.
    //
    // LockedDomains is the whole reason a picker can be built on a palette's engine. It does not
    // filter anything itself - Domains already does - it records which part of the filter the author
    // may not change, so the UI draws that chip unremovable and nothing can widen it. Without it a
    // picker asking for a ShapeId could be talked into handing its caller something else entirely.
    //
    // SpanFilter answers both "at this frame" and "in this range": a single frame is a one-frame span,
    // and overlap against it is exactly visibility at that frame. It is INTERNAL - set by a caller,
    // never typed by an author and never drawn as a chip - because it is how a picker narrows global
    // data to the part its own field is about, not a preference about searching.
    //
    // TWO FIELDS ARE DELIBERATELY NOT CHECKED BY Accepts: ExcludeSubtreeRoot needs the scope's parent
    // chain, ShapeFacets needs a ShapeId decode. Both would drag a level, a registry or a catalogue
    // into a struct whose whole value is being pure - so the source that owns that knowledge applies
    // them through ISearchScopedFilter instead.

    /// <summary> Everything one search asks for. </summary>
    public readonly struct SearchQuery
    {
        /// <summary> The text to match, tokens already stripped. Empty means "everything accepted". </summary>
        public readonly string Text;

        public readonly SearchDomainMask Domains;
        public readonly SearchContentKindMask Kinds;
        public readonly SearchOriginMask Origins;
        public readonly SearchTag RequiredTags;
        public readonly SearchTag ExcludedTags;

        /// <summary> Keep only entries overlapping this span. Internal to the caller - never author-typed. </summary>
        public readonly FrameSpan? SpanFilter;

        /// <summary> Drop this object and every descendant of it (an object may not become its own parent). </summary>
        public readonly ObjectId ExcludeSubtreeRoot;

        // SEPARATE FROM ExcludeSubtreeRoot although a parent picker sets both to the same object,
        // because they are two different questions about it: one is "what may not be my parent by
        // graph shape", the other "what may not be my parent by depth budget". A picker that
        // excluded a subtree for some other reason would want the first and not the second.

        /// <summary> Drop candidates that would push a chain past LevelRules.MaxObjectDepth once
        /// this object - with everything under it - is parented to them. </summary>
        public readonly ObjectId DepthFitRoot;

        /// <summary> Which built-in shape parameters survive, or null for the whole catalogue. </summary>
        public readonly ShapeFacetFilter? ShapeFacets;

        /// <summary> Domains the author may not widen past. None means the query is free. </summary>
        public readonly SearchDomainMask LockedDomains;

        public SearchQuery(string text, SearchDomainMask domains,
            SearchContentKindMask kinds = SearchContentKindMask.All,
            SearchOriginMask origins = SearchOriginMask.All,
            SearchTag requiredTags = SearchTag.None, SearchTag excludedTags = SearchTag.None,
            FrameSpan? spanFilter = null, ObjectId excludeSubtreeRoot = default,
            ObjectId depthFitRoot = default, ShapeFacetFilter? shapeFacets = null,
            SearchDomainMask lockedDomains = SearchDomainMask.None)
        {
            Text = text ?? string.Empty;
            Domains = domains;
            Kinds = kinds;
            Origins = origins;
            RequiredTags = requiredTags;
            ExcludedTags = excludedTags;
            SpanFilter = spanFilter;
            ExcludeSubtreeRoot = excludeSubtreeRoot;
            DepthFitRoot = depthFitRoot;
            ShapeFacets = shapeFacets;
            LockedDomains = lockedDomains;
        }

        /// <summary> Content search's starting point - what the level itself holds. </summary>
        public static SearchQuery Content(string text = null)
            => new(text, SearchDomainMask.Content);

        /// <summary> Command search's starting point - registered commands, and nothing else. </summary>
        public static SearchQuery Commands(string text = null)
            => new(text, SearchDomainMask.Command);

        /// <summary> A picker's starting point - one domain, locked, plus whatever else the caller narrows. </summary>
        public static SearchQuery Locked(SearchDomain domain, string text = null)
            => new(text, domain.ToMask(), lockedDomains: domain.ToMask());

        public SearchQuery WithText(string text)
            => new(text, Domains, Kinds, Origins, RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, DepthFitRoot, ShapeFacets, LockedDomains);

        public SearchQuery WithDomains(SearchDomainMask domains)
            => new(Text, Narrow(domains), Kinds, Origins, RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, DepthFitRoot, ShapeFacets, LockedDomains);

        public SearchQuery WithKinds(SearchContentKindMask kinds)
            => new(Text, Domains, kinds, Origins, RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, DepthFitRoot, ShapeFacets, LockedDomains);

        public SearchQuery WithOrigins(SearchOriginMask origins)
            => new(Text, Domains, Kinds, origins, RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, DepthFitRoot, ShapeFacets, LockedDomains);

        public SearchQuery WithTags(SearchTag required, SearchTag excluded)
            => new(Text, Domains, Kinds, Origins, required, excluded, SpanFilter,
                ExcludeSubtreeRoot, DepthFitRoot, ShapeFacets, LockedDomains);

        public SearchQuery WithSpanFilter(FrameSpan? spanFilter)
            => new(Text, Domains, Kinds, Origins, RequiredTags, ExcludedTags, spanFilter,
                ExcludeSubtreeRoot, DepthFitRoot, ShapeFacets, LockedDomains);

        public SearchQuery WithFrameFilter(int frame)
            => WithSpanFilter(new FrameSpan(frame, 1));

        public SearchQuery WithExcludedSubtree(ObjectId root)
            => new(Text, Domains, Kinds, Origins, RequiredTags, ExcludedTags, SpanFilter, root,
                DepthFitRoot, ShapeFacets, LockedDomains);

        /// <summary> Narrow to the parents this object can actually be moved under without breaching
        /// LevelRules.MaxObjectDepth. </summary>
        public SearchQuery WithDepthFit(ObjectId root)
            => new(Text, Domains, Kinds, Origins, RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, root, ShapeFacets, LockedDomains);

        public SearchQuery WithShapeFacets(ShapeFacetFilter? facets)
            => new(Text, Domains, Kinds, Origins, RequiredTags, ExcludedTags, SpanFilter,
                ExcludeSubtreeRoot, DepthFitRoot, facets, LockedDomains);

        /// <summary> Requested domains clipped to what the lock allows - a lock can only ever narrow. </summary>
        public SearchDomainMask Narrow(SearchDomainMask requested)
            => LockedDomains == SearchDomainMask.None ? requested : requested & LockedDomains;

        /// <summary> Whether this entry passes every filter except the text match. </summary>
        public bool Accepts(in SearchEntry entry)
        {
            if (!Domains.Accepts(entry.Domain)) return false;
            if (!entry.Tags.HasAll(RequiredTags)) return false;
            if (!entry.Tags.HasNone(ExcludedTags)) return false;

            // A narrowed kind mask drops an entry that has no kind for the same reason a span filter
            // drops an entry with no span: it is outside the question, not the zeroth answer to it.
            // An untouched mask is All, so a command or a resource passes exactly as before.
            if (Kinds != SearchContentKindMask.All && !Kinds.Accepts(entry.Kind)) return false;

            // Same rule for the origin axis, which only a resource answers - see SearchOrigin.
            if (Origins != SearchOriginMask.All && !Origins.Accepts(entry.Origin)) return false;

            if (SpanFilter.HasValue && (!entry.HasSpan || !entry.Span.Overlaps(SpanFilter.Value)))
                return false;

            return true;
        }
    }
}