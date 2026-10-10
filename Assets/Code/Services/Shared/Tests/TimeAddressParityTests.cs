using System.Globalization;
using System.Reflection;
using BH.SDK.Agent;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The SDK cannot see BH.Shared, so TimeAddress carries its own copy of the seconds arithmetic.
    // This assembly sees both, which makes it the only place the two can be held equal.
    [TestFixture]
    public class TimeAddressParityTests
    {
        private static readonly string[] Seconds =
        {
            "0", "0.5", "1", "2", "12.5", "0.1", "0.3", "0.7", "2.2", "59.99", "123.456", "1234.567",
            "0.016667", "0.033333", "0.041667", "0.0208333",
        };

        // By reflection: this test assembly does not reference Newtonsoft, which TimeAddress's JToken
        // overloads name, so the string overloads cannot be called directly.
        private static int Parse(string method, string text, int framerate)
        {
            var info = typeof(TimeAddress).GetMethod(method,
                new[] { typeof(string), typeof(int), typeof(int).MakeByRefType(), typeof(string).MakeByRefType() });
            var args = new object[] { text, framerate, 0, null };

            Assert.IsTrue((bool)info.Invoke(null, args), (string)args[3]);
            return (int)args[2];
        }

        private static readonly int[] Framerates = { 24, 25, 30, 48, 60, 90, 120, 144 };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SecondsForm_GivesTheFrameSharedFrameUtilsGives()
        {
            foreach (var framerate in Framerates)
            foreach (var text in Seconds)
            {
                var seconds = float.Parse(text, CultureInfo.InvariantCulture);

                var sdk = Parse("TryParseFrame", "s:" + text, framerate);
                Assert.AreEqual(FrameUtils.ToFrame(seconds, framerate), sdk, $"s:{text} at {framerate} fps");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SecondsForm_OfADuration_GivesTheCountSharedFrameUtilsGives()
        {
            foreach (var framerate in Framerates)
            foreach (var text in Seconds)
            {
                var seconds = float.Parse(text, CultureInfo.InvariantCulture);
                var shared = FrameUtils.ToFrameCount(seconds, framerate);
                if (shared < 1) continue;

                var sdk = Parse("TryParseDuration", "s:" + text, framerate);
                Assert.AreEqual(shared, sdk, $"s:{text} at {framerate} fps");
            }
        }
    }
}
