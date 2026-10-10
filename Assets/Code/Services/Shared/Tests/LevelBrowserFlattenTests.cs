using BH.Services.Shared.Levels;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // Flatten removes real line breaks that nowrap does not; the LENGTH is the contract (highlights index
    // into it).
    public class LevelBrowserFlattenTests
    {
        [TestCase("Volcano", "Volcano")]
        [TestCase("Two\nlines", "Two lines")]
        [TestCase("Windows\r\nnewline", "Windows  newline")]
        [TestCase("Tabbed\tname", "Tabbed name")]
        [TestCase("\n\nleading", "  leading")]
        [TestCase("trailing\n", "trailing ")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Flatten_TurnsEveryBreakIntoASpace(string text, string expected)
        {
            var actual = LevelBrowserView.Flatten(text);

            Assert.AreEqual(expected, actual);
            Assert.AreEqual(text.Length, actual.Length, "Flatten has to preserve every index.");
        }

        // Runs of whitespace are deliberately NOT collapsed - collapsing is what would move the
        // highlight marks - so a description written with a blank line between paragraphs shows two
        // spaces there. The cell's width is what hides it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Flatten_DoesNotCollapseRuns()
        {
            Assert.AreEqual("one    two", LevelBrowserView.Flatten("one\n\r\n\ntwo"));
        }

        // Nothing to do is the common case - most names carry no break at all - and the answer is
        // the same instance rather than a copy of it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Flatten_OfAPlainString_AllocatesNothing()
        {
            const string plain = "An ordinary level name";

            Assert.AreSame(plain, LevelBrowserView.Flatten(plain));
        }

        [TestCase(null)]
        [TestCase("")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Flatten_OfNothing_IsThatNothing(string text)
        {
            Assert.AreEqual(text, LevelBrowserView.Flatten(text));
        }
    }
}
