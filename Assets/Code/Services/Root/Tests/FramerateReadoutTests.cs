using BH.Services.Root.Utils;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    /// <summary> FramerateReadout: vsync outranks the cap, and -1 means 30 on a phone but nothing on a
    /// desktop. </summary>
    public class FramerateReadoutTests
    {
        [TestCase(1, 60, 144d, false, 144)]
        [TestCase(2, 60, 120d, false, 60)]
        [TestCase(0, 90, 144d, false, 90)]
        [TestCase(0, -1, 144d, false, FramerateReadout.Unlimited)]
        [TestCase(0, -1, 60d, true, FramerateReadout.MobileDefault)]
        [TestCase(0, 120, 60d, true, 120)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_ReadsWhatTheEngineHolds(int vSync, int target, double refresh, bool mobile, int expected)
            => Assert.AreEqual(expected, FramerateReadout.Resolve(vSync, target, refresh, mobile));
    }
}
