using System.Collections.Generic;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;

namespace BH.Services.Shared.Search
{
    // The drawing half over ISearchSource's data half: collecting is testable without a panel, binding not.
    // BindCell FILLS a cell the view owns; only the PICTURE (triangles, UV rect, colour matrix) stays here.

    /// <summary> A search source that can also draw its own results. </summary>
    public interface ISearchProvider : ISearchSource
    {
        /// <summary>How this domain's results are arranged - see SearchCellLayout.</summary>
        SearchCellLayout Layout { get; }

        /// <summary>The key of what a picker locked to this domain is called ("Select Shape").</summary>
        string PickerTitleKey { get; }

        /// <summary>
        /// Which origins this domain can ever produce. A domain with one tier says so rather than None:
        /// chips and badge both hide under "fewer than two tiers" (SearchOrigin).
        /// </summary>
        SearchOriginMask OfferedOrigins { get; }

        /// <summary> Fills a cleared cell with one entry. </summary>
        void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges);

        /// <summary>
        /// Options this domain always offers regardless of the caller - Prefab's and Theme's "None"
        /// were unconditional long before this existed. The caller's own go on top of these.
        /// </summary>
        void CollectFixedOptions(List<SearchFixedOption> output, SearchPayload current);
    }
}
