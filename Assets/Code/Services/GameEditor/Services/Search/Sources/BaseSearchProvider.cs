using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using BH.Shared.Localization;
using VContainer;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;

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
        public abstract string PickerTitleKey { get; }

        // METHOD INJECTION, and the reason is arithmetic: eleven leaves each carry their own
        // constructor, so threading one more argument through all of them - to reach code that lives
        // in this base and nowhere else - would put the same line in eleven files and in every leaf
        // written after them. Nothing here resolves a key before the container is built.
        [Inject]
        public void InjectLocalization(ILocalizedText text) => Text = text;

        /// <summary> Resolves this provider's own keys. Assigned by the container. </summary>
        protected ILocalizedText Text { get; private set; }

        public virtual SearchCellLayout Layout => SearchCellLayout.Grid;

        /// <summary>Nothing but a resource has an origin, so a domain that has one says so itself.</summary>
        public virtual SearchOriginMask OfferedOrigins => SearchOriginMask.None;

        /// <summary>Most domains hand a value back or open a screen; each says which.</summary>
        public abstract string ActionLabelKey { get; }

        /// <summary>What KIND of thing this domain holds, shown on every row - "Shape", "Theme".
        /// The domain's own enum key by default, so a new domain is named by existing.</summary>
        public virtual string TypeLabelKey => EnumKeys.Key(Domain);

        public abstract UniTask CollectAsync(List<SearchEntry> output, CancellationToken token);

        public virtual void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges)
        {
            cell.SetTitle(entry.Title, ranges);
            cell.SetType(Text.Get(TypeLabelKey));
            cell.SetSubtitle(entry.Subtitle);
            cell.SetBadge(OriginBadge(entry.Origin));
            cell.SetActionLabel(Text.Get(ActionLabelKey));
            BindPreview(cell, entry);
        }

        /// <summary> The origin's own word, or null where every row of this domain would say it. </summary>
        protected string OriginBadge(SearchOrigin origin)
        {
            // MORE THAN ONE tier, the same test SearchFilterBar applies to its chips - not `== All`,
            // which silently blanked every two-tier domain the moment Library joined the mask.
            var offered = (int)OfferedOrigins;
            if ((offered & (offered - 1)) == 0 || origin == SearchOrigin.None) return null;
            return Text.Get(EnumKeys.Key(origin));
        }

        /// <summary> The one genuinely per-domain part - what this entry looks like. </summary>
        protected virtual void BindPreview(SearchCell cell, in SearchEntry entry) => cell.Preview.SetEmpty();

        public virtual void CollectFixedOptions(List<SearchFixedOption> output, SearchPayload current)
        {
        }

        public abstract void Activate(in SearchEntry entry);

        // Yielding is the source's own job (see ISearchSource) - only it knows what a unit of its work
        // costs. A resource collection is tens of entries and never needs one; the object domain is
        // the only one that can reach LevelRules.MaxObjects, and it yields itself.

        /// <summary> A collection small enough to gather inside one frame. </summary>
        protected static UniTask Completed => UniTask.CompletedTask;
    }
}