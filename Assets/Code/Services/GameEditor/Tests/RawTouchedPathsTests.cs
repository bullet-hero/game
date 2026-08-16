using BH.Services.GameEditor.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The override dot's whole state. The ancestor half is the part worth pinning: without it a change
    // three levels down a collapsed branch is invisible, and a Raw session looks empty until every
    // branch is opened by hand.

    [TestFixture]
    public class RawTouchedPathsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Fresh_HasNoChanges()
        {
            var touched = new RawTouchedPaths();

            Assert.IsFalse(touched.HasChanges);
            Assert.AreEqual(0, touched.Count);
            Assert.IsFalse(touched.IsTouched("level"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mark_RecordsThePathItself()
        {
            var touched = new RawTouchedPaths();
            touched.Mark("level.game.objects[3].layer");

            Assert.IsTrue(touched.HasChanges);
            Assert.AreEqual(1, touched.Count);
            Assert.IsTrue(touched.IsTouched("level.game.objects[3].layer"));
            Assert.IsFalse(touched.IsTouchedBelow("level.game.objects[3].layer"), "a leaf has nothing below it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mark_LightsUpEveryAncestor()
        {
            var touched = new RawTouchedPaths();
            touched.Mark("level.game.objects[3].layer");

            Assert.IsTrue(touched.IsTouchedBelow("level.game.objects[3]"));
            Assert.IsTrue(touched.IsTouchedBelow("level.game.objects"));
            Assert.IsTrue(touched.IsTouchedBelow("level.game"));
            Assert.IsTrue(touched.IsTouchedBelow("level"));

            Assert.IsFalse(touched.IsTouched("level.game"), "an ancestor was not itself rewritten");
            Assert.IsFalse(touched.IsTouchedBelow("meta"), "the other root is untouched");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mark_CountsOnePathOnce()
        {
            var touched = new RawTouchedPaths();
            touched.Mark("level.settings.framerate");
            touched.Mark("level.settings.framerate");

            Assert.AreEqual(1, touched.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Mark_IgnoresAnEmptyPath()
        {
            var touched = new RawTouchedPaths();
            touched.Mark(null);
            touched.Mark(string.Empty);

            Assert.IsFalse(touched.HasChanges);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_ForgetsBothHalves()
        {
            var touched = new RawTouchedPaths();
            touched.Mark("level.game.objects[3].layer");

            touched.Clear();

            Assert.IsFalse(touched.HasChanges);
            Assert.IsFalse(touched.IsTouched("level.game.objects[3].layer"));
            Assert.IsFalse(touched.IsTouchedBelow("level.game"));
        }
    }
}
