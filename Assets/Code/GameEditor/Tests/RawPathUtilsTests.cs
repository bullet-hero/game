using BH.GameEditor.Raw;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // The grammar is Raw's own - it was shared with the SDK's ModificationKey.Path until that
    // address became a ModificationFields number, and nothing outside this folder constrains it now.
    // These cases are therefore the whole specification of it rather than half of one.

    [TestFixture]
    public class RawPathUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Member_OnEmptyParent_IsTheNameAlone()
        {
            Assert.AreEqual("lvl", RawPathUtils.Member(string.Empty, "lvl"));
            Assert.AreEqual("lvl", RawPathUtils.Member(null, "lvl"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Member_UnderAParent_IsDotted()
        {
            Assert.AreEqual("level.gme", RawPathUtils.Member("level", "gme"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Item_IsBracketed()
        {
            Assert.AreEqual("pos[0]", RawPathUtils.Item("pos", 0));
            Assert.AreEqual("[0]", RawPathUtils.Index(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Composed_MatchesTheModificationKeyGrammar()
        {
            var path = RawPathUtils.Member(RawPathUtils.Item("pos", 0), "v");
            Assert.AreEqual("pos[0].v", path);
        }
    }
}
