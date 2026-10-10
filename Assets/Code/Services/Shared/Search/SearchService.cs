using System;
using System.Collections.Generic;
using System.Threading;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Search
{
    // The per-keystroke part only: filter, score, keep the best N by BOUNDED INSERTION - an empty query
    // matches everything and a sort would order LevelRules.MaxObjects rows to show twenty. A new call cancels
    // the previous token, and a cancelled call never touches the caller's results list.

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

        // onPartial re-ranks the whole set each time, never merges: ranking is global, so the order must not
        // depend on which domain finished first.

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

        // Score, then the domain's own catalogue Order, then name. Order is compared WITHIN ONE DOMAIN only.
        // Origin is not read here (a filter, not a rank): every provider numbers both tiers with one counter.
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

    // A filter SearchQuery cannot express because it walks the model (an object's own subtree). Keeping it
    // out of SearchQuery.Accepts keeps that struct pure.

    /// <summary> A source that applies a filter of its own on top of the query's. </summary>
    public interface ISearchScopedFilter
    {
        /// <summary>
        /// Called once per query before any entry is asked, like ISearchLiveTagSource.PrepareLiveTags: a
        /// whole-scope measurement is taken here so Accepts stays one parent-chain walk.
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
        /// Called once per query before any entry is asked: build a lookup structure here, because
        /// ResolveLiveTags runs per entry and anything beyond a hash probe becomes a scan per object.
        /// </summary>
        void PrepareLiveTags();

        /// <summary> Tags true of this entry right now, folded onto what the index stored. </summary>
        SearchTag ResolveLiveTags(in SearchEntry entry);
    }
}