using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE REGRESSION THIS FILE EXISTS FOR is silent in every way that matters: a member appended to
    // one of these enums and forgotten here simply never appears in its dropdown. Nothing throws,
    // nothing logs, the screen looks finished, and the setting is unreachable.
    //
    // It is worth a test rather than a convention because the arrays exist precisely BECAUSE the
    // enums are not in ladder order any more - TextureSizeLimit's Side512 is 5 and Side8192 is 6,
    // since a member's number is what a settings file stores and a rung may only be appended. The
    // day someone adds Side16384, this is what says so.
    //
    // SettingsValues itself is out of EditMode's reach entirely (it queries a live UI Toolkit panel),
    // which is why the arrays live in a class of their own - the same extraction ClipboardService's
    // own policy needed for the same reason.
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
