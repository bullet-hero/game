using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models.Search;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SearchQuery.Accepts - every filter axis except the text match, which is SearchMatcher's.
    /// The case worth reading twice is the span filter against an entry that has no span: a command
    /// is not "at frame 0", it is outside the question, so a frame filter drops it.
    /// </summary>
    public class SearchQueryFilterTests
    {
        private static SearchEntry Object(string title, int start, int duration,
            SearchOrigin origin = SearchOrigin.User, SearchTag tags = SearchTag.None)
            => SearchEntry.OfSpanned(SearchDomain.Object, origin, SearchPayload.FromInt(1), title,
                new FrameSpan(start, duration), tags: tags);

        private static SearchEntry Command(string title, SearchTag tags = SearchTag.None)
            => SearchEntry.Of(SearchDomain.Command, SearchOrigin.Game, SearchPayload.FromInt(0),
                title, tags: tags);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Accepts_FiltersByDomain()
        {
            var query = SearchQuery.Locked(SearchDomain.Object);

            Assert.IsTrue(query.Accepts(Object("a", 0, 10)));
            Assert.IsFalse(query.Accepts(Command("a")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Accepts_FiltersByOrigin()
        {
            var query = SearchQuery.Everything().WithOrigins(SearchOrigin.User);

            Assert.IsTrue(query.Accepts(Object("a", 0, 10)));
            Assert.IsFalse(query.Accepts(Object("a", 0, 10, SearchOrigin.Game)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_RequiresEveryRequiredTag()
        {
            var query = SearchQuery.Everything()
                .WithTags(SearchTag.Unused | SearchTag.Inactive, SearchTag.None);

            Assert.IsTrue(query.Accepts(Object("a", 0, 10, tags: SearchTag.Unused | SearchTag.Inactive)));
            Assert.IsFalse(query.Accepts(Object("a", 0, 10, tags: SearchTag.Unused)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_RejectsAnyExcludedTag()
        {
            var query = SearchQuery.Everything().WithTags(SearchTag.None, SearchTag.Disabled);

            Assert.IsTrue(query.Accepts(Command("play")));
            Assert.IsFalse(query.Accepts(Command("play", SearchTag.Disabled)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_SpanFilterKeepsOverlappingEntriesOnly()
        {
            var query = SearchQuery.Everything().WithSpanFilter(new FrameSpan(10, 10)); // [10, 20)

            Assert.IsTrue(query.Accepts(Object("inside", 12, 2)));
            Assert.IsTrue(query.Accepts(Object("straddles start", 5, 10)));
            Assert.IsTrue(query.Accepts(Object("straddles end", 15, 10)));
            Assert.IsFalse(query.Accepts(Object("before", 0, 10)), "[0,10) ends where the filter starts");
            Assert.IsFalse(query.Accepts(Object("after", 20, 5)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_FrameFilterIsAOneFrameSpan()
        {
            var query = SearchQuery.Everything().WithFrameFilter(15);

            Assert.IsTrue(query.Accepts(Object("covers it", 10, 10)));
            Assert.IsFalse(query.Accepts(Object("ends before it", 10, 5)));
        }

        // A spanless entry is outside the question a frame filter asks, not at frame zero. Keeping it
        // would put every command in a list narrowed to one frame of the timeline.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_SpanFilterDropsSpanlessEntries()
        {
            var query = SearchQuery.Everything().WithFrameFilter(0);

            Assert.IsFalse(query.Accepts(Command("play")));
            Assert.IsTrue(SearchQuery.Everything().Accepts(Command("play")),
                "without a span filter it is accepted as usual");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Narrow_LockOnlyEverNarrows()
        {
            var locked = SearchQuery.Locked(SearchDomain.Shape);

            Assert.AreEqual(SearchDomainMask.Shape, locked.Narrow(SearchDomainMask.All));
            Assert.AreEqual(SearchDomainMask.None, locked.Narrow(SearchDomainMask.Object));
            Assert.AreEqual(SearchDomainMask.All, SearchQuery.Everything().Narrow(SearchDomainMask.All));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WithDomains_CannotEscapeTheLock()
        {
            var widened = SearchQuery.Locked(SearchDomain.Shape).WithDomains(SearchDomainMask.All);

            Assert.AreEqual(SearchDomainMask.Shape, widened.Domains);
            Assert.AreEqual(SearchDomainMask.Shape, widened.LockedDomains, "the lock survives the copy");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToMask_RoundTripsEveryDomain()
        {
            foreach (SearchDomain domain in System.Enum.GetValues(typeof(SearchDomain)))
            {
                var mask = domain.ToMask();

                if (domain == SearchDomain.None)
                {
                    Assert.AreEqual(SearchDomainMask.None, mask);
                    continue;
                }

                Assert.AreNotEqual(SearchDomainMask.None, mask, $"{domain} has no mask bit");
                Assert.IsTrue(mask.Accepts(domain));
                Assert.IsTrue(SearchDomainMask.All.Accepts(domain), $"{domain} is missing from All");
            }
        }
    }
}
