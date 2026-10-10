using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // One report per domain that landed (a duplicate redraws a 497-cell grid). Async Task per
    // AsyncDisciplineTests.
    public class SearchIndexReportTests
    {
        private sealed class FakeSource : ISearchSource
        {
            public SearchDomain Domain { get; }
            public string ActionLabelKey => "action";

            public FakeSource(SearchDomain domain) => Domain = domain;

            public UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
            {
                output.Add(SearchEntry.Of(Domain, SearchPayload.FromInt(1), "one"));
                return UniTask.CompletedTask;
            }

            public void Activate(in SearchEntry entry)
            {
            }
        }

        private static SearchIndexService Index(params SearchDomain[] domains)
        {
            var sources = new List<ISearchSource>();
            foreach (var domain in domains) sources.Add(new FakeSource(domain));
            return new SearchIndexService(new SearchSourceRegistry(sources));
        }

        private static async Task<int> Reports(SearchIndexService index, SearchDomainMask domains)
        {
            var count = 0;
            await index.EnsureFreshAsync(domains, CancellationToken.None, () => count++);
            return count;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task EnsureFresh_OneDirtyDomain_ReportsOnce()
        {
            var index = Index(SearchDomain.Shape);
            Assert.AreEqual(1, await Reports(index, SearchDomainMask.Shape));
        }

        // The case the trailing report exists for: nothing was collected, so nothing reported on its
        // own, and the caller still needs one or a repeat query leaves the previous results drawn.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task EnsureFresh_AlreadyFreshDomain_StillReportsOnce()
        {
            var index = Index(SearchDomain.Shape);
            await Reports(index, SearchDomainMask.Shape);

            Assert.AreEqual(1, await Reports(index, SearchDomainMask.Shape));
        }

        // Progressive filling is the whole reason reports are per domain rather than one at the end:
        // each domain that lands makes the list usable again.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task EnsureFresh_TwoDirtyDomains_ReportsOncePerDomain()
        {
            var index = Index(SearchDomain.Object, SearchDomain.AudioTrack);
            Assert.AreEqual(2, await Reports(index, SearchDomainMask.Content));
        }

        // A domain already fresh contributes to the rebuilt one's report rather than to one of its
        // own - a report re-reads every requested domain out of the index, not just the last.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task EnsureFresh_OneFreshOneDirty_ReportsOnce()
        {
            var index = Index(SearchDomain.Object, SearchDomain.AudioTrack);
            await Reports(index, SearchDomainMask.Object);

            Assert.AreEqual(1, await Reports(index, SearchDomainMask.Content));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task EnsureFresh_NoRequestedDomain_ReportsNothing()
        {
            var index = Index(SearchDomain.Shape);
            Assert.AreEqual(0, await Reports(index, SearchDomainMask.Theme));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task EnsureFresh_AfterInvalidation_CollectsAndReportsAgain()
        {
            var index = Index(SearchDomain.Shape);
            await Reports(index, SearchDomainMask.Shape);

            index.Invalidate(SearchDomainMask.Shape);
            Assert.AreEqual(1, await Reports(index, SearchDomainMask.Shape));
            Assert.AreEqual(1, index.Entries(SearchDomain.Shape).Count);
        }
    }
}