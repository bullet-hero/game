using BH.Services.Shared.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    // Every branch here is a real screen position an author reaches by right-clicking near an edge,
    // which is exactly where the old timeline-local menu went off screen.
    public class AnchoredPopupLayoutMathTests
    {
        private static readonly float2 Panel = new(1000f, 800f);
        private static readonly float2 Menu = new(260f, 200f);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_WithRoomAhead_OpensAtThePress()
        {
            var position = AnchoredPopupLayoutMath.Resolve(new float2(100f, 100f), Menu, Panel);

            Assert.AreEqual(100f, position.x, 0.001f);
            Assert.AreEqual(100f, position.y, 0.001f);
        }

        // Flipped, not slid: sliding would leave an item sitting under the cursor that opened it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NearRightEdge_FlipsLeftOfThePress()
        {
            var position = AnchoredPopupLayoutMath.Resolve(new float2(900f, 100f), Menu, Panel);

            Assert.AreEqual(900f - Menu.x, position.x, 0.001f);
            Assert.AreEqual(100f, position.y, 0.001f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NearBottomEdge_FlipsAboveThePress()
        {
            var position = AnchoredPopupLayoutMath.Resolve(new float2(100f, 750f), Menu, Panel);

            Assert.AreEqual(100f, position.x, 0.001f);
            Assert.AreEqual(750f - Menu.y, position.y, 0.001f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_InTheBottomRightCorner_FlipsOnBothAxes()
        {
            var position = AnchoredPopupLayoutMath.Resolve(new float2(990f, 790f), Menu, Panel);

            Assert.AreEqual(990f - Menu.x, position.x, 0.001f);
            Assert.AreEqual(790f - Menu.y, position.y, 0.001f);
        }

        // A menu taller than the panel fits nowhere; keeping its top visible is what leaves the first
        // items reachable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_MenuLargerThanPanel_PinsToTheOrigin()
        {
            var position = AnchoredPopupLayoutMath.Resolve(new float2(50f, 50f),
                new float2(1200f, 900f), Panel);

            Assert.AreEqual(0f, position.x, 0.001f);
            Assert.AreEqual(0f, position.y, 0.001f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NegativePress_NeverPlacesTheMenuOffTheTopLeft()
        {
            var position = AnchoredPopupLayoutMath.Resolve(new float2(-30f, -30f), Menu, Panel);

            Assert.AreEqual(0f, position.x, 0.001f);
            Assert.AreEqual(0f, position.y, 0.001f);
        }
    }
}
