using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The whole rule is "the digits after the LAST underscore are an id, everything else is a name
    // the author wrote" - so most of these cases are about what must NOT be rewritten.
    public class NameIdSuffixTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rewrite_ReplacesTheIdSuffix()
        {
            Assert.AreEqual("Shape_42", NameIdSuffix.Rewrite("Shape_12", 42));
            Assert.AreEqual("Track_7", NameIdSuffix.Rewrite("Track_0", 7));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rewrite_TakesTheLastUnderscoreOnly()
        {
            Assert.AreEqual("Boss_wave_3", NameIdSuffix.Rewrite("Boss_wave_11", 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rewrite_AddsNothingToANameWithoutOne()
        {
            // Inventing a suffix would name objects the author chose not to name.
            Assert.AreEqual("intro", NameIdSuffix.Rewrite("intro", 5));
            Assert.AreEqual("", NameIdSuffix.Rewrite("", 5));
            Assert.IsNull(NameIdSuffix.Rewrite(null, 5));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rewrite_LeavesASuffixThatIsNotPurelyDigits()
        {
            Assert.AreEqual("Wave_2b", NameIdSuffix.Rewrite("Wave_2b", 9));
            Assert.AreEqual("Boss_v2_intro", NameIdSuffix.Rewrite("Boss_v2_intro", 9));
            Assert.AreEqual("Shape_-1", NameIdSuffix.Rewrite("Shape_-1", 9));
            Assert.AreEqual("Shape_", NameIdSuffix.Rewrite("Shape_", 9));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rewrite_AWholeNameThatIsASuffix()
        {
            Assert.AreEqual("_9", NameIdSuffix.Rewrite("_12", 9));
        }
    }
}
