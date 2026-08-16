using System.Collections.Generic;
using System.Threading;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Views.Search;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // What every provider shares, so a leaf is only the part that is actually about its own domain.
    // The nine pickers this replaces each rebuilt the same skeleton - a title, an id in a corner, a
    // "this is the current value" border, a game-defined and a user-defined section - and the drift
    // between those copies is exactly what one base removes.
    //
    // BindCell is deliberately NOT the extension point. A leaf overrides BindPreview, which is the
    // only part that is genuinely per-domain; title, subtitle and badge come out of the entry, which
    // the leaf already filled while collecting. A leaf that needed to override BindCell wholesale
    // would be a sign its entries are missing a field.

    /// <summary> Shared skeleton for a search provider over one domain. </summary>
    public abstract class BaseSearchProvider : ISearchProvider
    {
        /// <summary>Badge text for a thing shipped with the game.</summary>
        protected const string GameBadge = "Game";

        /// <summary>Badge text for a thing authored inside the level.</summary>
        protected const string UserBadge = "Level";

        public abstract SearchDomain Domain { get; }
        public abstract string PickerTitle { get; }

        public virtual SearchCellLayout Layout => SearchCellLayout.Grid;

        /// <summary>Most domains hand a value back or open a screen; each says which.</summary>
        public abstract string ActionLabel { get; }

        /// <summary>What KIND of thing this domain holds, shown on every row - "Shape", "Theme".</summary>
        public virtual string TypeLabel => Domain.ToString();

        public abstract UniTask CollectAsync(List<SearchEntry> output, CancellationToken token);

        public virtual void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges)
        {
            cell.SetTitle(entry.Title, ranges);
            cell.SetType(TypeLabel);
            cell.SetSubtitle(entry.Subtitle);
            cell.SetBadge(entry.Origin == SearchOrigin.Game ? GameBadge : UserBadge);
            cell.SetActionLabel(ActionLabel);
            BindPreview(cell, entry);
        }

        /// <summary> The one genuinely per-domain part - what this entry looks like. </summary>
        protected virtual void BindPreview(SearchCell cell, in SearchEntry entry) => cell.Preview.SetEmpty();

        public virtual void CollectFixedOptions(List<SearchFixedOption> output, SearchPayload current) { }

        public abstract void Activate(in SearchEntry entry);

        // Yielding is the source's own job (see ISearchSource) - only it knows what a unit of its work
        // costs. A resource collection is tens of entries and never needs one; the object domain is
        // the only one that can reach LevelRules.MaxObjects, and it yields itself.

        /// <summary> A collection small enough to gather inside one frame. </summary>
        protected static UniTask Completed => UniTask.CompletedTask;
    }
}
