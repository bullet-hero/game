using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A member appended to an enum and forgotten here never appears in its dropdown; silent.
    // Docs/TESTING-LOCKS.md
    public class SettingsEnumOrdersTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryOfferedOrder_CoversItsEnumExactlyOnce()
        {
            AssertCovers(SettingsEnumOrders.TextureCompression);
            AssertCovers(SettingsEnumOrders.TextureSize);
            AssertCovers(SettingsEnumOrders.TextureMipmaps);
            AssertCovers(SettingsEnumOrders.TextureFilter);
            AssertCovers(SettingsEnumOrders.TextureCompressionQuality);
        }

        // Auto is the default of every one of these, and a dropdown whose default is not its first
        // row reads as a setting somebody already changed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryOrder_OffersAutoFirst()
        {
            Assert.AreEqual(TextureCompressionMode.Auto, SettingsEnumOrders.TextureCompression[0]);
            Assert.AreEqual(TextureSizeLimit.Auto, SettingsEnumOrders.TextureSize[0]);
            Assert.AreEqual(TextureMipmapMode.Auto, SettingsEnumOrders.TextureMipmaps[0]);
            Assert.AreEqual(TextureFilterMode.Auto, SettingsEnumOrders.TextureFilter[0]);
            Assert.AreEqual(TextureCompressionQuality.Auto,
                SettingsEnumOrders.TextureCompressionQuality[0]);
        }

        // The one order whose sequence is itself the meaning: the ladder has to read smallest to
        // largest, which is exactly what the enum's own numbering can no longer say.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TextureSize_ReadsAsALadder()
        {
            Assert.AreEqual(
                new[]
                {
                    TextureSizeLimit.Auto, TextureSizeLimit.Unlimited, TextureSizeLimit.Side512,
                    TextureSizeLimit.Side1024, TextureSizeLimit.Side2048, TextureSizeLimit.Side4096,
                    TextureSizeLimit.Side8192,
                },
                SettingsEnumOrders.TextureSize);
        }

        private static void AssertCovers<TEnum>(TEnum[] order) where TEnum : struct, Enum
        {
            var declared = (TEnum[])Enum.GetValues(typeof(TEnum));
            var offered = new HashSet<TEnum>(order);

            Assert.AreEqual(order.Length, offered.Count,
                typeof(TEnum).Name + " offers a value twice");
            Assert.AreEqual(declared.Length, order.Length,
                typeof(TEnum).Name + " offers a different number of values than it declares");

            foreach (var value in declared)
                Assert.IsTrue(offered.Contains(value),
                    typeof(TEnum).Name + "." + value + " is declared but never offered");
        }
    }
}
