using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.GameEditor.Services.Search
{
    // The collected entries, per domain, kept current against a level that is being edited. Two ways
    // in, and the difference between them is the whole design:
    //
    // - a DIRTY domain is collected again from scratch. Correct for anything structural, and the
    //   fallback for every operation SearchInvalidation does not recognise;
    // - a PATCHED object is re-read by id and replaced in place. This is what keeps a rename cheap on
    //   a level holding LevelRules.MaxObjects (262 144) objects, which is the only reason any of this
    //   is incremental at all.
    //
    // A patch is a RE-READ, never a delta. TryBuild returning false means the object is gone and the
    // entry is dropped, so a delete, an undone creation and a redone one are one case rather than
    // three - and no operation has to describe what it did beyond naming an id.
    //
    // The index deliberately stores AUTHORED spans (RectObject.Span), not resolved ones
    // (FrameSpanFitMath.TryResolve). That is what makes patching sound: shrinking a parent changes
    // every descendant's RESOLVED span, so an index of resolved spans would go stale across a subtree
    // on an edit that names one object. "What actually plays right now" is a different question and
    // has its own answer - the InFrame tag, resolved per query below.

    /// <summary> Collected search entries per domain, kept fresh against the open level. </summary>
    public class SearchIndexService : IDisposable
    {
        private readonly SearchSourceRegistry _sources;

        private readonly Dictionary<SearchDomain, SearchDomainIndex> _domains = new();
        private readonly List<ObjectId> _pendingPatches = new();
        private readonly List<ObjectId> _invalidationScratch = new();
        private readonly CompositeDisposable _disposables = new(4);

        public SearchIndexService(SearchSourceRegistry sources, LevelEditor levelEditor,
            PlayerService playerService)
        {
            _sources = sources;

            foreach (var source in _sources.All)
                _domains[source.Domain] = new SearchDomainIndex();

            levelEditor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);

            // Every id, span and resource reference in the index is answered by the level that was
            // open when it was built - the same reason ClipboardService clears its buffers here.
            playerService.LevelInitialized.Subscribe(_ => InvalidateAll()).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        /// <summary> Marks every domain for a full rebuild - a level change, a scope change. </summary>
        public void InvalidateAll()
        {
            _pendingPatches.Clear();
            foreach (var index in _domains.Values) index.Dirty = true;
        }

        /// <summary> Marks these domains for a full rebuild. </summary>
        public void Invalidate(SearchDomainMask domains)
        {
            foreach (var pair in _domains)
            {
                if (domains.Accepts(pair.Key)) pair.Value.Dirty = true;
            }
        }

        private void OnOperationApplied(LevelEditorOperation operation)
        {
            _invalidationScratch.Clear();
            var result = SearchInvalidation.Resolve(operation, _invalidationScratch);

            Invalidate(result.FullRebuild);

            // A domain about to be rebuilt whole has no use for patches into it.
            if (!result.FullRebuild.Accepts(SearchDomain.Object))
                _pendingPatches.AddRange(_invalidationScratch);
        }

        // onDomainReady fires as each domain finishes rather than only at the end, and that is what
        // makes results appear PROGRESSIVELY instead of all at once after the slowest domain. The
        // commands and the small resource collections are ready in the same frame the query starts;
        // the object domain, which is the only one that can reach LevelRules.MaxObjects, arrives
        // chunk by chunk afterwards. A caller that does not care passes null.

        /// <summary>
        /// Brings every requested domain up to date, reporting each as it becomes usable. Rebuilds are
        /// chunked across frames and honour <paramref name="token"/>; a superseded call simply stops.
        /// </summary>
        public async UniTask EnsureFreshAsync(SearchDomainMask domains, CancellationToken token,
            System.Action onDomainReady = null)
        {
            ApplyPendingPatches();

            var reportedAny = false;

            foreach (var source in _sources.All)
            {
                if (!domains.Accepts(source.Domain)) continue;
                if (!_domains.TryGetValue(source.Domain, out var index)) continue;

                if (!index.Dirty)
                {
                    // Already collected - it contributes to the very first report rather than to none.
                    reportedAny = true;
                    continue;
                }

                await RebuildAsync(source, index, token);
                if (token.IsCancellationRequested) return;

                reportedAny = true;
                onDomainReady?.Invoke();
            }

            // Everything was already fresh, so no rebuild reported anything - the caller still needs
            // one report, or a repeat query would leave the list showing the previous one's results.
            if (reportedAny) onDomainReady?.Invoke();
        }

        private async UniTask RebuildAsync(ISearchSource source, SearchDomainIndex index, CancellationToken token)
        {
            index.Clear();
            await source.CollectAsync(index.Buffer, token);

            // A cancelled rebuild leaves the domain dirty on purpose: what it collected is a prefix of
            // the truth, and keeping it would be worse than collecting again - a picker would open on
            // a partial list with nothing saying so.
            if (token.IsCancellationRequested) return;

            if (source is IPatchableSearchSource) index.BuildIdMap();
            index.Dirty = false;
        }

        // Patches are applied lazily, at query time rather than at edit time. Editing is the hot path
        // and a search is not: a forty-object drag emits forty patches the author may never search
        // for, and doing the work here means a burst of edits costs one pass over what survived it.
        private void ApplyPendingPatches()
        {
            if (_pendingPatches.Count == 0) return;

            if (!_sources.TryGet(SearchDomain.Object, out var source)
                || source is not IPatchableSearchSource patchable
                || !_domains.TryGetValue(SearchDomain.Object, out var index))
            {
                _pendingPatches.Clear();
                return;
            }

            // Nothing to patch INTO - the domain is about to be collected whole anyway.
            if (index.Dirty)
            {
                _pendingPatches.Clear();
                return;
            }

            for (var i = 0; i < _pendingPatches.Count; i++)
            {
                var objectId = _pendingPatches[i];
                var exists = patchable.TryBuild(objectId, out var entry);
                index.Patch(objectId.value, exists, entry);
            }

            _pendingPatches.Clear();
        }

        /// <summary> The collected entries of one domain. Empty for a domain with no source. </summary>
        public IReadOnlyList<SearchEntry> Entries(SearchDomain domain)
            => _domains.TryGetValue(domain, out var index) ? index.Entries : Array.Empty<SearchEntry>();

        /// <summary> Whether this domain needs collecting before it can be queried. </summary>
        public bool IsDirty(SearchDomain domain)
            => !_domains.TryGetValue(domain, out var index) || index.Dirty;

        /// <summary>Objects re-read but not yet folded in - a query applies them before reading.</summary>
        public int PendingPatchCount => _pendingPatches.Count;
    }
}
