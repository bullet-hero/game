using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // Pins the order and labels of the line a bug report is read in; the build type is appended last.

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
