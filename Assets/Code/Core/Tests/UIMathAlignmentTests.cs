using BH.Core.Utils;
using BH.SDK;
using BH.Shared;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Core.Tests
{
    [TestFixture]
    public class UIMathAlignmentTests
    {
        private static void AssertAnchor(float2 alignment, float x, float y)
        {
            var anchor = UIMath.AlignmentToUIAnchor(alignment);
            Assert.AreEqual(x, anchor.x, 1e-6f);
            Assert.AreEqual(y, anchor.y, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AlignmentToUIAnchor_Corners_FlipTheVerticalAxisOnly()
        {
            AssertAnchor(alignment.left_bottom, 0f, 1f);
            AssertAnchor(alignment.left_top, 0f, 0f);
            AssertAnchor(alignment.right_bottom, 1f, 1f);
            AssertAnchor(alignment.right_top, 1f, 0f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AlignmentToUIAnchor_Center_IsItsOwnMirror()
        {
            AssertAnchor(alignment.center_middle, 0.5f, 0.5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AlignmentToUIAnchor_OutOfRange_IsClampedIntoView()
        {
            AssertAnchor(new float2(-3f, 7f), 0f, 0f);
            AssertAnchor(new float2(7f, -3f), 1f, 1f);
        }
    }
}
