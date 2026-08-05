using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class DebugUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsDebug_RunningInsideEditor_ReturnsTrue()
        {
            // EditMode tests always run with UNITY_EDITOR defined, so this branch always wins.
            Assert.IsTrue(DebugUtils.IsDebug());
        }
    }
}
