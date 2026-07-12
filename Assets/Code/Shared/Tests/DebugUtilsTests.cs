using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class DebugUtilsTests
    {
        [Test]
        public void IsDebug_RunningInsideEditor_ReturnsTrue()
        {
            // EditMode tests always run with UNITY_EDITOR defined, so this branch always wins.
            Assert.IsTrue(DebugUtils.IsDebug());
        }
    }
}
