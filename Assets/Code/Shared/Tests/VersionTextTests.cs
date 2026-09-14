using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // WHAT IS PINNED HERE IS THE SHAPE A BUG REPORT IS READ IN. The three numbers are separate axes
    // that happen to start equal, so a line dropping its labels or reordering them is a line nobody
    // can act on - and two of the three would look correct while meaning the other one. The build
    // type after them is one more unlabelled tail read by position (BuildTypeTextTests pins its own
    // order); what this fixture owes it is that it is appended rather than woven in.

    /// <summary> That the version line reads <c>gv X, sv Y, mg Z</c> and then the build type. </summary>
    [TestFixture]
    public class VersionTextTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_LabelsEachAxisAndEndsWithoutAFullStop()
        {
            Assert.AreEqual("gv 0.5.5, sv 0.5.5, mg 1, Windows, Steam, Release",
                VersionText.Build("0.5.5", "0.5.5", 1, "Windows, Steam, Release"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_KeepsTheThreeAxesInOrderWhenTheyDiffer()
        {
            // The case the labels exist for: once they diverge, position alone decides the meaning.
            Assert.AreEqual("gv 1.2.3, sv 0.9.0, mg 4, Linux, Independent, Debug",
                VersionText.Build("1.2.3", "0.9.0", 4, "Linux, Independent, Debug"));
        }

        // A caller with no build type to give leaves the line exactly as it was before there was
        // one, rather than ending it on a comma - the three numbers are still a usable answer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_WithoutABuildTypeEndsOnTheNumbers()
        {
            Assert.AreEqual("gv 1.2.3, sv 0.9.0, mg 4", VersionText.Build("1.2.3", "0.9.0", 4, null));
            Assert.AreEqual("gv 1.2.3, sv 0.9.0, mg 4", VersionText.Build("1.2.3", "0.9.0", 4, string.Empty));
        }
    }
}
