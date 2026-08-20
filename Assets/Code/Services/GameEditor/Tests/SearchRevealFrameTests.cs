using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services.Search;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary> SearchNavigationService.ResolveRevealFrame - where a search result puts the
    /// playhead: nowhere when it already sees the thing, the nearest playing frame otherwise. </summary>
    [TestFixture]
    public class SearchRevealFrameTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_InsideSpan_DoesNotMove()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(120, SearchNavigationService.ResolveRevealFrame(span, 120));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_OnStartFrame_DoesNotMove()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(100, SearchNavigationService.ResolveRevealFrame(span, 100));
        }

        // The span is half-open, so its last playing frame is EndFrame - 1 and standing on it must
        // count as seeing the object - the off-by-one that would otherwise jump on the last frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_OnLastFrame_DoesNotMove()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(149, span.LastFrame);
            Assert.AreEqual(149, SearchNavigationService.ResolveRevealFrame(span, 149));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_OnEndFrame_MovesBackToLastFrame()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(150, span.EndFrame);
            Assert.AreEqual(149, SearchNavigationService.ResolveRevealFrame(span, 150));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_BeforeSpan_MovesToStart()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(100, SearchNavigationService.ResolveRevealFrame(span, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_AfterSpan_MovesToLastFrame()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(149, SearchNavigationService.ResolveRevealFrame(span, 10000));
        }

        // A one-frame span has no interior, so both edges are the same frame and neither direction
        // may overshoot it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_SingleFrameSpan_LandsOnThatFrame()
        {
            var span = new FrameSpan(42, 1);

            Assert.AreEqual(42, SearchNavigationService.ResolveRevealFrame(span, 0));
            Assert.AreEqual(42, SearchNavigationService.ResolveRevealFrame(span, 42));
            Assert.AreEqual(42, SearchNavigationService.ResolveRevealFrame(span, 43));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveRevealFrame_AnchoredSpan_IgnoresAnchors()
        {
            var span = new FrameSpan(100, 50, FrameAnchor.Both);

            Assert.AreEqual(120, SearchNavigationService.ResolveRevealFrame(span, 120));
            Assert.AreEqual(100, SearchNavigationService.ResolveRevealFrame(span, 5));
            Assert.AreEqual(149, SearchNavigationService.ResolveRevealFrame(span, 500));
        }
    }
}
