using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Views.Search;

namespace BH.Services.GameEditor.Services.Search
{
    // The drawing half, on top of ISearchSource's data half. Split because collecting is testable
    // without a panel and binding is not - UI Toolkit dispatches events only for controls on a live
    // panel, the same constraint that put ShapeMeshGraph outside the canvas that draws it.
    //
    // BindCell FILLS a cell it does not own. That is the whole difference from the nine CreateCell
    // methods this replaces: the cell, its selection border, its title, its badge and its recycling
    // belong to the view, while the PICTURE - a shape's triangles, a texture's UV sub-rect, a theme's
    // colour matrix, an ease curve - stays with the provider that knows what it means.

    /// <summary> A search source that can also draw its own results. </summary>
    public interface ISearchProvider : ISearchSource
    {
        /// <summary>How this domain's results are arranged - see SearchCellLayout.</summary>
        SearchCellLayout Layout { get; }

        /// <summary>The key of what a picker locked to this domain is called ("Select Shape").</summary>
        string PickerTitleKey { get; }

        /// <summary>
        /// Which origins this domain can ever produce - see SearchOrigin. A domain with only one of
        /// them says so rather than saying None: the chips and the badge are both hidden by the same
        /// "fewer than two tiers" rule, so the day the game ships a resource of a kind it currently
        /// does not, this one line is the whole change.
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
