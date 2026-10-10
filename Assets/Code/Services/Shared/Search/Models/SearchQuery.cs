using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Search.Models
{
    // One value for everything a search asks for: a palette and a locked picker differ by CONTENTS only.
    // LockedDomains records what the author may not change (a lock only NARROWS); SpanFilter is internal.
    // Accepts skips ExcludeSubtreeRoot and ShapeFacets (they need a level or catalogue): ISearchScopedFilter.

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

        // SEPARATE from ExcludeSubtreeRoot: "not my parent by graph shape" vs "by depth budget".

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