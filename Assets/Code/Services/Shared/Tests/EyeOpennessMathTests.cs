using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE STILL EDGE IS THE PROPERTY, not the two numbers: the upper amount must leave the bottom
    // edge exactly where it was and the lower amount the top edge, because that is the whole
    // difference between an eye being LIDDED and an eye being SHRUNK. Both edges are derived from
    // the scale/offset pair here the same way AvatarData does it, so a sign slip in either half
    // fails these rather than showing up as an avatar that squints oddly.

    /// <summary>
    /// <see cref="EyeOpennessMath"/>: closing an eye by squashing it rather than covering it.
    /// </summary>
    public class EyeOpennessMathTests
    {
        private const float Tolerance = 0.0001f;
        private const float Height = 0.35f;

        private static float TopEdge(float openTop, float openBottom)
            => EyeOpennessMath.OffsetY(openTop, openBottom, Height)
               + EyeOpennessMath.Visible(openTop, openBottom) * 0.5f * Height;

        private static float BottomEdge(float openTop, float openBottom)
            => EyeOpennessMath.OffsetY(openTop, openBottom, Height)
               - EyeOpennessMath.Visible(openTop, openBottom) * 0.5f * Height;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FullyOpen_IsTheEyeItself()
        {
            Assert.AreEqual(1f, EyeOpennessMath.Visible(0f, 0f), Tolerance);
            Assert.AreEqual(0f, EyeOpennessMath.OffsetY(0f, 0f, Height), Tolerance);
        }

        [TestCase(1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(1f, 1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FullyClosed_ShowsNothing(float openTop, float openBottom)
            => Assert.AreEqual(0f, EyeOpennessMath.Visible(openTop, openBottom), Tolerance);

        // A blink drives the upper amount alone, which is the path every avatar in the game takes
        // several times a minute.

        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(0.75f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UpperLid_LeavesTheBottomEdgeAlone(float openTop)
        {
            Assert.AreEqual(BottomEdge(0f, 0f), BottomEdge(openTop, 0f), Tolerance);
            Assert.AreEqual((0.5f - openTop) * Height, TopEdge(openTop, 0f), Tolerance);
        }

        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(0.75f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LowerLid_LeavesTheTopEdgeAlone(float openBottom)
        {
            Assert.AreEqual(TopEdge(0f, 0f), TopEdge(0f, openBottom), Tolerance);
            Assert.AreEqual((openBottom - 0.5f) * Height, BottomEdge(0f, openBottom), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BothLids_MeetInTheMiddle()
        {
            Assert.AreEqual(0f, EyeOpennessMath.OffsetY(0.4f, 0.4f, Height), Tolerance);
            Assert.AreEqual(0.2f, EyeOpennessMath.Visible(0.4f, 0.4f), Tolerance);
        }

        // AvatarEmote lerps towards its target every frame and nothing clamps what an emote asset
        // carries, so an out-of-range amount is data this has to survive rather than a caller bug.

        [TestCase(-1f, 0f, 1f)]
        [TestCase(2f, 0f, 0f)]
        [TestCase(0f, -1f, 1f)]
        [TestCase(0f, 2f, 0f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OutOfRangeAmounts_Clamp(float openTop, float openBottom, float expected)
            => Assert.AreEqual(expected, EyeOpennessMath.Visible(openTop, openBottom), Tolerance);
    }
}
