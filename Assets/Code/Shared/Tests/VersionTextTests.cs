using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // WHAT IS PINNED HERE IS THE SHAPE A BUG REPORT IS READ IN. The three numbers are separate axes
    // that happen to start equal, so a line dropping its labels or reordering them is a line nobody
    // can act on - and two of the three would look correct while meaning the other one.

    /// <summary> That the version line reads <c>gv X, sv Y, mg Z</c> and nothing else. </summary>
    [TestFixture]
    public class VersionTextTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_LabelsEachAxisAndEndsWithoutAFullStop()
        {
            Assert.AreEqual("gv 0.5.5, sv 0.5.5, mg 1", VersionText.Build("0.5.5", "0.5.5", 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_KeepsTheThreeAxesInOrderWhenTheyDiffer()
        {
            // The case the labels exist for: once they diverge, position alone decides the meaning.
            Assert.AreEqual("gv 1.2.3, sv 0.9.0, mg 4", VersionText.Build("1.2.3", "0.9.0", 4));
        }
    }
}
