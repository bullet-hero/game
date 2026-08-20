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
    // THE BADGE CARRIES THE ORIGIN, BUT ONLY WHERE THE DOMAIN HAS TWO. It once carried "Game"/"Level"
    // on every row of every domain, which said the same word for every row of most of them - a prefab
    // is always the level's, an ease is always the game's - and that is why it was emptied. Tying it
    // to OfferedOrigins is what brings it back without bringing that back: one condition drives both
    // the badge and the picker's chips, so a domain never shows one without the other.
    // CommandSearchProvider overrides BindCell wholesale and puts the command's key there instead.
    //
    // BindCell is deliberately NOT the extension point. A leaf overrides BindPreview, which is the
    // only part that is genuinely per-domain; title, subtitle and badge come out of the entry, which
    // the leaf already filled while collecting. A leaf that needed to override BindCell wholesale
    // would be a sign its entries are missing a field.

    /// <summary> Shared skeleton for a search provider over one domain. </summary>
    public abstract class BaseSearchProvider : ISearchProvider
    {
        public abstract SearchDomain Domain { get; }
        public abstract string PickerTitle { get; }

        public virtual SearchCellLayout Layout => SearchCellLayout.Grid;

        /// <summary>Nothing but a resource has an origin, so a domain that has one says so itself.</summary>
        public virtual SearchOriginMask OfferedOrigins => SearchOriginMask.None;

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
            cell.SetBadge(OriginBadge(entry.Origin));
            cell.SetActionLabel(ActionLabel);
            BindPreview(cell, entry);
        }

        /// <summary> The origin's own word, or null where every row of this domain would say it. </summary>
        protected string OriginBadge(SearchOrigin origin)
            => OfferedOrigins == SearchOriginMask.All ? origin.GetLabel() : null;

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
