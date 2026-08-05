using BH.Shared.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Shared.Tests
{
    public class ColorUtilsTests
    {
        private const float Epsilon = 1e-4f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InverseRGBA_InvertsAllFourChannels()
        {
            var result = new float4(0.2f, 0.4f, 0.6f, 0.8f).InverseRGBA();
            Assert.IsTrue(BHMath.Approximately(new float4(0.8f, 0.6f, 0.4f, 0.2f), result, Epsilon));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InverseRGB_InvertsColorButLeavesAlpha()
        {
            var result = new float4(0.2f, 0.4f, 0.6f, 0.8f).InverseRGB();
            Assert.IsTrue(BHMath.Approximately(new float4(0.8f, 0.6f, 0.4f, 0.8f), result, Epsilon));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InverseA_InvertsAlphaButLeavesColor()
        {
            var result = new float4(0.2f, 0.4f, 0.6f, 0.8f).InverseA();
            Assert.IsTrue(BHMath.Approximately(new float4(0.2f, 0.4f, 0.6f, 0.2f), result, Epsilon));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InverseRGBA_Float4x4_InvertsEachColumn()
        {
            var colors = new float4x4(
                new float4(0f, 0f, 0f, 1f),
                new float4(1f, 1f, 1f, 1f),
                new float4(0.5f, 0.5f, 0.5f, 0.5f),
                new float4(0.2f, 0.3f, 0.4f, 1f));

            var result = colors.InverseRGBA();

            Assert.AreEqual(new float4(1f, 1f, 1f, 0f), result.c0);
            Assert.AreEqual(new float4(0f, 0f, 0f, 0f), result.c1);
            Assert.AreEqual(new float4(0.5f, 0.5f, 0.5f, 0.5f), result.c2);
            Assert.AreEqual(new float4(0.8f, 0.7f, 0.6f, 0f), result.c3);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InverseRGB_Float4x4_LeavesAlphaOfEachColumn()
        {
            var colors = new float4x4(
                new float4(0f, 0f, 0f, 1f),
                new float4(1f, 1f, 1f, 0.5f),
                new float4(0.5f, 0.5f, 0.5f, 0.5f),
                new float4(0.2f, 0.3f, 0.4f, 1f));

            var result = colors.InverseRGB();

            Assert.AreEqual(1f, result.c0.w);
            Assert.AreEqual(0.5f, result.c1.w);
            Assert.IsTrue(BHMath.Approximately(new float4(1f, 1f, 1f, 1f), result.c0, Epsilon));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InverseA_Float4x4_OnlyInvertsAlphaOfEachColumn()
        {
            var colors = new float4x4(
                new float4(0.2f, 0.3f, 0.4f, 1f),
                new float4(0.2f, 0.3f, 0.4f, 0f),
                new float4(0.2f, 0.3f, 0.4f, 0.25f),
                new float4(0.2f, 0.3f, 0.4f, 0.75f));

            var result = colors.InverseA();

            Assert.AreEqual(new float4(0.2f, 0.3f, 0.4f, 0f), result.c0);
            Assert.AreEqual(new float4(0.2f, 0.3f, 0.4f, 1f), result.c1);
            Assert.AreEqual(new float4(0.2f, 0.3f, 0.4f, 0.75f), result.c2);
            Assert.AreEqual(new float4(0.2f, 0.3f, 0.4f, 0.25f), result.c3);
        }
    }
}
