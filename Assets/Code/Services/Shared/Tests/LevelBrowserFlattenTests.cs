using BH.Services.Shared.Levels;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A level card draws its name and its description on one line each. `white-space: nowrap` in
    // LevelBrowserStyle.uss stops UI Toolkit from WRAPPING them, but a line break that is really in
    // the string is honoured whatever that property says - so a description typed as three
    // paragraphs made a three-line row, and the ellipsis never appeared because nothing had
    // overflowed horizontally. Flatten is what closes that half.
    //
    // THE LENGTH IS THE CONTRACT, not the prettiness: SearchMatcher scores the original string and
    // SearchHighlight marks the matched characters by INDEX into it, so one character out for one
    // character in is what keeps a highlight on the letters it was computed for. Every case below
    // asserts the length as well as the text for that reason.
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
