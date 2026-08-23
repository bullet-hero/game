using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models.Search;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services.Search
{
    // The data half of a search provider, deliberately separate from the drawing half: collecting
    // entries is testable without a panel, while binding a cell is not (UI Toolkit dispatches events
    // only for controls on a live panel - the reason ShapeMeshGraph lives outside its canvas). A
    // provider implements both; the index only ever holds this one.
    //
    // Collecting is async because a level may hold LevelRules.MaxObjects (262 144) objects and a
    // whole-domain pass cannot happen inside one frame. Yielding is the SOURCE's job, not the index's:
    // only the source knows what a unit of its own work costs, and a source over a dozen presets that
    // yielded on the index's schedule would take several frames to produce twelve rows.

    /// <summary> Collects one domain's searchable entries, and carries out choosing one. </summary>
    public interface ISearchSource
    {
        /// <summary>Which domain every entry this source produces belongs to.</summary>
        SearchDomain Domain { get; }

        // Spelled out on every row rather than left to be learned, because the palette mixes domains
        // and the answer genuinely differs between neighbouring rows: an object is selected, a command
        // is run, a marker is jumped to, a resource opens the screen it lives on. A row that does not
        // say which is a row the author has to press to find out.

        /// <summary>What choosing one of this source's results will do - "Select", "Execute", ...</summary>
        string ActionLabelKey { get; }

        /// <summary>
        /// Appends this domain's entries to <paramref name="output"/>, which the caller has cleared.
        /// Long passes must yield periodically and honour <paramref name="token"/>.
        /// </summary>
        UniTask CollectAsync(List<SearchEntry> output, CancellationToken token);

        /// <summary> Carries out choosing this entry - select it, open it, run it. </summary>
        void Activate(in SearchEntry entry);
    }

    // Patching exists for one reason and one domain: rebuilding 262k object entries after a rename is
    // absurd, and an object is the only thing whose identity the invalidation table can name (see
    // SearchInvalidation). A source that cannot answer "what is this id NOW" simply does not implement
    // this, and its domain is always rebuilt whole.
    //
    // TryBuild is a re-read, never a delta: returning false means "there is no such entry any more"
    // and the index drops it. That is what makes a delete and an undone creation the same case.

    // A row can change without the query changing: an audio preview reaching the end of its clip has
    // to put the play icon back, and nothing about the search asked it to. The source cannot redraw
    // anything itself - it has no list - so it says WHEN and the surface showing it decides how.

    /// <summary> A source whose rows can change appearance on their own. </summary>
    public interface ISearchRepaintSource
    {
        /// <summary>Raised when this source's rows should be re-bound without re-querying.</summary>
        event System.Action RepaintRequested;
    }

    /// <summary> A source that can rebuild one entry by id instead of the whole domain. </summary>
    public interface IPatchableSearchSource : ISearchSource
    {
        /// <summary> The current entry for this id, or false if it no longer exists. </summary>
        bool TryBuild(ObjectId objectId, out SearchEntry entry);
    }
}
