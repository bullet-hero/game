using BH.Shared.Extensions;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Tests
{
    public class ColorExtensionsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToHex_Float4_FullAlpha_OmitsAlphaChannel()
        {
            var hex = new float4(1f, 0f, 0f, 1f).ToHex();
            Assert.AreEqual("#FF0000", hex);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToHex_Float4_PartialAlpha_IncludesAlphaChannel()
        {
            var hex = new float4(1f, 0f, 0f, 0.6f).ToHex();
            Assert.AreEqual("#FF000099", hex);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToHex_Float4_Green_ProducesExpectedComponentOrder()
        {
            var hex = new float4(0f, 1f, 0f, 1f).ToHex();
            Assert.AreEqual("#00FF00", hex);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToHex_Color_FullAlpha_OmitsAlphaChannel()
        {
            var hex = new Color(0f, 0f, 1f, 1f).ToHex();
            Assert.AreEqual("#0000FF", hex);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToHex_Color_PartialAlpha_IncludesAlphaChannel()
        {
            var hex = new Color(0f, 0f, 1f, 0.6f).ToHex();
            Assert.AreEqual("#0000FF99", hex);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToHex_Black_ProducesAllZeroes()
        {
            var hex = new Color(0f, 0f, 0f, 1f).ToHex();
            Assert.AreEqual("#000000", hex);
        }
    }
}
