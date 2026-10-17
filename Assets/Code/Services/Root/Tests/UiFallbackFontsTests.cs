using System.Linq;
using BH.Services.Root.Utils;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    /// <summary> UiFallbackFonts: the reader's own Han face moves first, everything else keeps the
    /// authored order, and KR never moves. </summary>
    public class UiFallbackFontsTests
    {
        private static readonly string[] All = { "Noto Sans SC", "Noto Sans TC", "Noto Sans JP", "Noto Sans KR" };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Arrange_KeepsAuthoredOrder_ForNonHanReader()
            => CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, UiFallbackFonts.Arrange(All, null));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Arrange_MovesTcFront_ForTraditionalReader()
            => CollectionAssert.AreEqual(new[] { 1, 0, 2, 3 }, UiFallbackFonts.Arrange(All, "zh-Hant"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Arrange_MovesJpFront_ForJapaneseReader()
            => CollectionAssert.AreEqual(new[] { 2, 0, 1, 3 }, UiFallbackFonts.Arrange(All, "ja"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Arrange_KeepsOrder_ForSimplifiedReader()
            => CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, UiFallbackFonts.Arrange(All, "zh-Hans"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Arrange_NeverMovesKr()
            => CollectionAssert.AreEqual(new[] { 0, 1 },
                UiFallbackFonts.Arrange(new[] { "Noto Sans SC", "Noto Sans KR" }, "ja"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Arrange_Empty()
            => Assert.IsEmpty(UiFallbackFonts.Arrange(new string[0], "ja"));

        // A reorder of the array silently changes the form of every shared Han glyph.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Authored_IsScTcJpKr()
            => CollectionAssert.AreEqual(All, UiFallbackFonts.Authored.Select(face => face.Family).ToArray());
    }
}
