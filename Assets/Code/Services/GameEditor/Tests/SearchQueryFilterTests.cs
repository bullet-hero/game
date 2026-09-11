using BH.SDK.Models.Primitives;
using NUnit.Framework;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SearchQuery.Accepts - every filter axis except the text match, which is SearchMatcher's.
    /// Two cases are worth reading twice, and they are the same case: a span filter against an entry
    /// with no span, and a kind mask against an entry with no kind. Neither is "the zeroth answer" -
    /// a command is not at frame 0 and is not a Rect - so a narrowed filter drops it.
    /// </summary>
    public class SearchQueryFilterTests
    {
        private static SearchEntry Object(string title, int start, int duration,
            SearchTag tags = SearchTag.None, SearchContentKind kind = SearchContentKind.Rect)
            => SearchEntry.OfSpanned(SearchDomain.Object, SearchPayload.FromInt(1), title,
                new FrameSpan(start, duration), tags: tags, kind: kind);

        private static SearchEntry Command(string title, SearchTag tags = SearchTag.None)
            => SearchEntry.Of(SearchDomain.Command, SearchPayload.FromInt(0), title, tags: tags);

        private static SearchEntry Resource(string title, SearchOrigin origin)
            => SearchEntry.Of(SearchDomain.Shape, SearchPayload.FromInt(3), title, origin: origin);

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
        public void Accepts_FiltersByContentKind()
        {
            var query = SearchQuery.Content().WithKinds(SearchContentKindMask.Shape);

            Assert.IsTrue(query.Accepts(Object("a", 0, 10, kind: SearchContentKind.Shape)));
            Assert.IsFalse(query.Accepts(Object("a", 0, 10, kind: SearchContentKind.Rect)));
        }

        // The audio half of the kind axis: a track is not an object and carries no ObjectType, which
        // is the whole reason the axis is its own enum rather than ObjectType with a member added.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Accepts_KindAxisSpansBothContentDomains()
        {
            var track = SearchEntry.OfSpanned(SearchDomain.AudioTrack, SearchPayload.FromInt(2),
                "drums", new FrameSpan(0, 10), kind: SearchContentKind.AudioTrack);

            var onlyTracks = SearchQuery.Content().WithKinds(SearchContentKindMask.AudioTrack);
            var onlyObjects = SearchQuery.Content().WithKinds(SearchContentKindMask.Objects);

            Assert.IsTrue(onlyTracks.Accepts(track));
            Assert.IsFalse(onlyTracks.Accepts(Object("a", 0, 10)));

            Assert.IsTrue(onlyObjects.Accepts(Object("a", 0, 10)));
            Assert.IsFalse(onlyObjects.Accepts(track));
        }

        // An untouched mask is All, which is what lets every resource and every command keep passing
        // a query that never asked about kinds.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Accepts_KindlessEntryPassesAnUntouchedMaskAndFailsANarrowedOne()
        {
            Assert.IsTrue(SearchQuery.Commands().Accepts(Command("play")));

            var narrowed = SearchQuery.Commands().WithKinds(SearchContentKindMask.Objects);
            Assert.IsFalse(narrowed.Accepts(Command("play")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Accepts_FiltersByOrigin()
        {
            var onlyLevel = SearchQuery.Locked(SearchDomain.Shape).WithOrigins(SearchOriginMask.Level);

            Assert.IsTrue(onlyLevel.Accepts(Resource("my blob", SearchOrigin.Level)));
            Assert.IsFalse(onlyLevel.Accepts(Resource("Square", SearchOrigin.Game)));
        }

        // The kind axis' rule, on the axis that came back after it: an entry with no origin - an
        // object, a track, a command - is outside the question rather than the game's by default.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Accepts_OriginlessEntryPassesAnUntouchedMaskAndFailsANarrowedOne()
        {
            Assert.IsTrue(SearchQuery.Commands().Accepts(Command("play")));

            var narrowed = SearchQuery.Commands().WithOrigins(SearchOriginMask.Game);
            Assert.IsFalse(narrowed.Accepts(Command("play")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToMask_RoundTripsEveryOrigin()
        {
            foreach (SearchOrigin origin in System.Enum.GetValues(typeof(SearchOrigin)))
            {
                var mask = origin.ToMask();

                if (origin == SearchOrigin.None)
                {
                    Assert.AreEqual(SearchOriginMask.None, mask);
                    Assert.IsFalse(SearchOriginMask.All.Accepts(origin));
                    Assert.IsNull(origin.GetLabel(), "None has no word to put on a chip");
                    continue;
                }

                Assert.AreNotEqual(SearchOriginMask.None, mask, $"{origin} has no mask bit");
                Assert.IsTrue(mask.Accepts(origin));
                Assert.IsTrue(SearchOriginMask.All.Accepts(origin), $"{origin} is missing from All");
                Assert.IsNotEmpty(origin.GetLabel(), $"{origin} has no chip label");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_RequiresEveryRequiredTag()
        {
            var query = SearchQuery.Content()
                .WithTags(SearchTag.Placement | SearchTag.Inactive, SearchTag.None);

            Assert.IsTrue(query.Accepts(Object("a", 0, 10, tags: SearchTag.Placement | SearchTag.Inactive)));
            Assert.IsFalse(query.Accepts(Object("a", 0, 10, tags: SearchTag.Placement)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_RejectsAnyExcludedTag()
        {
            var query = SearchQuery.Commands().WithTags(SearchTag.None, SearchTag.Disabled);

            Assert.IsTrue(query.Accepts(Command("play")));
            Assert.IsFalse(query.Accepts(Command("play", SearchTag.Disabled)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_SpanFilterKeepsOverlappingEntriesOnly()
        {
            var query = SearchQuery.Content().WithSpanFilter(new FrameSpan(10, 10)); // [10, 20)

            Assert.IsTrue(query.Accepts(Object("inside", 12, 2)));
            Assert.IsTrue(query.Accepts(Object("straddles start", 5, 10)));
            Assert.IsTrue(query.Accepts(Object("straddles end", 15, 10)));
            Assert.IsFalse(query.Accepts(Object("before", FrameRules.MinFrame, 10 - FrameRules.MinFrame)),
                "a span ending exactly where the filter starts shares no frame with it");
            Assert.IsFalse(query.Accepts(Object("after", 20, 5)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Accepts_FrameFilterIsAOneFrameSpan()
        {
            var query = SearchQuery.Content().WithFrameFilter(15);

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
            var query = SearchQuery.Commands().WithFrameFilter(0);

            Assert.IsFalse(query.Accepts(Command("play")));
            Assert.IsTrue(SearchQuery.Commands().Accepts(Command("play")),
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
            Assert.AreEqual(SearchDomainMask.All, SearchQuery.Content().Narrow(SearchDomainMask.All));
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

        // Content is the two domains a content search looks through and nothing else - the eight
        // resource domains are picked through the field that needs them, never found here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContentMask_HoldsObjectsAndTracksOnly()
        {
            Assert.IsTrue(SearchDomainMask.Content.Accepts(SearchDomain.Object));
            Assert.IsTrue(SearchDomainMask.Content.Accepts(SearchDomain.AudioTrack));

            Assert.IsFalse(SearchDomainMask.Content.Accepts(SearchDomain.Command));
            Assert.IsFalse(SearchDomainMask.Content.Accepts(SearchDomain.Shape));
            Assert.IsFalse(SearchDomainMask.Content.Accepts(SearchDomain.Ease));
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

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToMask_RoundTripsEveryContentKind()
        {
            foreach (SearchContentKind kind in System.Enum.GetValues(typeof(SearchContentKind)))
            {
                var mask = kind.ToMask();

                if (kind == SearchContentKind.None)
                {
                    Assert.AreEqual(SearchContentKindMask.None, mask);
                    Assert.IsFalse(SearchContentKindMask.All.Accepts(kind));
                    continue;
                }

                Assert.AreNotEqual(SearchContentKindMask.None, mask, $"{kind} has no mask bit");
                Assert.IsTrue(mask.Accepts(kind));
                Assert.IsTrue(SearchContentKindMask.All.Accepts(kind), $"{kind} is missing from All");
            }
        }
    }
}
