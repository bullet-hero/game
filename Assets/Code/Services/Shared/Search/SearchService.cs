using System;
using System.Collections.Generic;
using System.Threading;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Search
{
    // Query -> ranked results. Everything expensive is upstream (SearchIndexService collects,
    // SearchMatcher scores); what lives here is the part that has to happen per keystroke: filter,
    // score, and keep the best N.
    //
    // Results are selected by BOUNDED INSERTION rather than by sorting the matches. The palette opens
    // on an empty query, which matches everything, so on a level near LevelRules.MaxObjects a sort
    // would order 262 144 rows to show twenty. Insertion into a list already capped at the display
    // limit is linear in the candidates and constant in memory.
    //
    // A superseded query stops rather than finishing: a new call cancels the previous one's token, the
    // same shape ObjectSearchService used before this replaced it. The caller owns the results list,
    // and a cancelled call never touches it.

    /// <summary> Runs a SearchQuery against the index and ranks what it finds. </summary>
    public class SearchService : IDisposable
    {
        /// <summary> One ranked row. </summary>
        public readonly struct Result
        {
            public readonly SearchEntry Entry;
            public readonly SearchMatch Match;

            public Result(in SearchEntry entry, in SearchMatch match)
            {
                Entry = entry;
                Match = match;
            }
        }

        private readonly SearchIndexService _index;
        private readonly SearchSourceRegistry _sources;
        private readonly ISearchLimits _limits;

        private CancellationTokenSource _cts = new();

        public SearchService(SearchIndexService index, SearchSourceRegistry sources,
            ISearchLimits limits)
        {
            _index = index;
            _sources = sources;
            _limits = limits;
        }

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
        }

        // onPartial fires every time another domain has finished collecting, with the ranked results
        // SO FAR. The whole set is re-ranked each time rather than merged in: ranking is global (a
        // late object can outrank an early command), so appending would leave the list in an order
        // that depends on which domain happened to finish first.

        /// <summary>
        /// Fills <paramref name="results"/> with the best matches for <paramref name="query"/>,
        /// calling <paramref name="onPartial"/> as each domain arrives, and superseding any call still
        /// in flight. A superseded call discards its own work and leaves the list untouched.
        /// </summary>
        public async UniTask QueryAsync(SearchQuery query, List<Result> results,
            Action onPartial = null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            await _index.EnsureFreshAsync(query.Domains, token, () =>
            {
                if (token.IsCancellationRequested) return;

                results.Clear();
                Collect(query, results);
                onPartial?.Invoke();
            });

            if (token.IsCancellationRequested) return;

            results.Clear();
            Collect(query, results);
        }

        /// <summary> The synchronous half - filter, score and rank what the index already holds. </summary>
        public void Collect(SearchQuery query, List<Result> results)
        {
            var limit = Math.Max(1, _limits.MaxResults);

            for (var s = 0; s < _sources.All.Count; s++)
            {
                var source = _sources.All[s];
                if (!query.Domains.Accepts(source.Domain)) continue;

                var live = source as ISearchLiveTagSource;
                live?.PrepareLiveTags();

                var scoped = source as ISearchScopedFilter;
                scoped?.PrepareScopedFilter(query);

                var entries = _index.Entries(source.Domain);

                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];

                    // Tags that describe NOW rather than the model - see ISearchLiveTagSource. Folded
                    // in before the filter so "tag:inframe" can be asked for at all.
                    if (live != null) entry = entry.WithTags(live.ResolveLiveTags(entry));

                    if (!query.Accepts(entry)) continue;
                    if (scoped != null && !scoped.Accepts(entry, query)) continue;
                    if (!SearchMatcher.TryMatch(entry.Title, query.Text, out var match)) continue;

                    Insert(results, new Result(entry, match), limit);
                }
            }
        }

        // Insertion sort into a list already capped at `limit`. Linear in the candidates, and the
        // early-out on the last kept row is what makes an empty query over a whole level cheap: once
        // the list is full, a row that cannot beat the worst kept one costs one comparison.
        private static void Insert(List<Result> results, in Result candidate, int limit)
        {
            if (results.Count >= limit && !IsBetter(candidate, results[^1])) return;

            var position = results.Count;
            while (position > 0 && IsBetter(candidate, results[position - 1])) position--;

            results.Insert(position, candidate);
            if (results.Count > limit) results.RemoveAt(results.Count - 1);
        }

        // Score first, then the domain's own catalogue order, then by name.
        //
        // A "game-defined before user-defined" tier used to sit between the first two, and removing it
        // is why every resource provider now numbers its two tiers with ONE running counter: an
        // untouched picker has to open in the order its grid used to draw, and the only honest place
        // for that fact is the catalogue position itself. An origin is not a rank - `SearchEntry
        // .Origin` came back as a FILTER the picker's chips write, and nothing here reads it.
        //
        // SearchEntry.Order is compared WITHIN ONE DOMAIN only. A catalogue position is a fact about
        // one collection - shape 0 is the square because that is where the shape catalogue starts -
        // and it says nothing about how that shape ranks against a command or an object, which is
        // exactly what the palette would have it decide if the domains were compared across.
        private static bool IsBetter(in Result candidate, in Result other)
        {
            if (candidate.Match.Score != other.Match.Score)
                return candidate.Match.Score > other.Match.Score;

            if (candidate.Entry.Domain == other.Entry.Domain &&
                candidate.Entry.Order != other.Entry.Order)
                return candidate.Entry.Order < other.Entry.Order;

            return string.CompareOrdinal(candidate.Entry.Title, other.Entry.Title) < 0;
        }
    }

    // A filter SearchQuery cannot express, because answering it means walking the model. Excluding an
    // object's own subtree is the case that exists: a parent picker must not offer the object being
    // reparented or any of its descendants, and deciding that needs the scope's parent chain. Keeping
    // it out of SearchQuery.Accepts is what keeps that struct pure and testable without a level.

    /// <summary> A source that applies a filter of its own on top of the query's. </summary>
    public interface ISearchScopedFilter
    {
        /// <summary>
        /// Called once per query, before any entry is asked about - the same split
        /// ISearchLiveTagSource.PrepareLiveTags makes, and for the same reason: a filter whose answer
        /// needs a measurement over the whole scope (a moved subtree's height, say) takes it here,
        /// so Accepts stays a walk of one parent chain rather than a scan per candidate.
        /// </summary>
        void PrepareScopedFilter(in SearchQuery query);

        /// <summary> Whether this entry survives the source's own scope-aware filtering. </summary>
        bool Accepts(in SearchEntry entry, in SearchQuery query);
    }

    // Some tags describe the moment rather than the model - whether an object is in the frame being
    // simulated right now. Baking one into the index would mean invalidating the index on every tick
    // of playback, so a source that has such a tag answers for it per query instead.

    /// <summary> A source with tags resolved per query rather than at collection time. </summary>
    public interface ISearchLiveTagSource
    {
        /// <summary>
        /// Called once per query, before any entry is asked about. This is where a source that needs
        /// a lookup structure builds it - ResolveLiveTags runs per entry, so anything more than a
        /// hash probe in there is a scan of the frame's contents repeated once per indexed object.
        /// </summary>
        void PrepareLiveTags();

        /// <summary> Tags true of this entry right now, folded onto what the index stored. </summary>
        SearchTag ResolveLiveTags(in SearchEntry entry);
    }
}