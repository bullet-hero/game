using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Primitives;
using BH.Services.Shared.Search.Models;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Search
{
    // The data half of a provider; the drawing half is ISearchProvider. Collecting is async and the SOURCE
    // yields: only it knows what a unit of its own work costs (objects reach LevelRules.MaxObjects).

    /// <summary> Collects one domain's searchable entries, and carries out choosing one. </summary>
    public interface ISearchSource
    {
        /// <summary>Which domain every entry this source produces belongs to.</summary>
        SearchDomain Domain { get; }

        // Spelled out on every row: the palette mixes domains, and what pressing a row does differs per row.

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

    // Patching is for the object domain alone, the only thing the invalidation table can name by id; a source
    // that cannot answer "what is this id NOW" does not implement it and is rebuilt whole.
    // TryBuild is a re-read, never a delta: false drops the entry, so delete and undone creation are one.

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
