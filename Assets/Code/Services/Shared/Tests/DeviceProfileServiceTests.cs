using BH.SDK.Models;
using BH.SDK.Models.Device;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;
using BH.Services.Shared.Performance;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> Which profile a score uses, and the settings it is scored under. </summary>
    public class DeviceProfileServiceTests
    {
        private const string Model = "phone";
        private const string Gpu = "gpu";

        private static DeviceProfile Measured() => new() { DeviceModel = Model, GpuName = Gpu, Trusted = true };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Choose_AProfileOfThisDevice_IsUsed()
        {
            var measured = Measured();

            Assert.AreSame(measured, DeviceProfileService.Choose(measured, Model, Gpu, null));
        }

        [TestCase("other phone", Gpu)]
        [TestCase(Model, "other gpu")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Choose_AProfileOfAnotherDevice_IsIgnored(string model, string gpu)
        {
            var reference = new DeviceProfile();

            Assert.AreSame(reference, DeviceProfileService.Choose(Measured(), model, gpu, reference));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Choose_AStaleProfileIsIgnored_AnUntrustedOneIsKept()
        {
            var untrusted = Measured();
            untrusted.Trusted = false;
            var stale = Measured();
            stale.BenchmarkVersion = PerformanceRules.BenchmarkVersion + 1;

            Assert.AreSame(untrusted, DeviceProfileService.Choose(untrusted, Model, Gpu, null));
            Assert.IsNull(DeviceProfileService.Choose(stale, Model, Gpu, null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ScoreSettingsOf_ReadsTheGraphicsSettings()
        {
            var settings = new UserSettings();
            settings.Graphics.FpsTarget = FramerateTarget.Fixed;
            settings.Graphics.FpsFixed = 90;
            settings.Graphics.Display.RenderScale = 0.5f;
            settings.Graphics.AntiAliasing.Type = AntiAliasingType.Fxaa;
            settings.Graphics.Effects.Render = false;
            settings.Graphics.PostProcessing.Render = false;

            var score = DeviceProfileService.ScoreSettingsOf(settings);

            Assert.AreEqual(90, score.TargetFps);
            Assert.AreEqual(0.5f, score.RenderScale);
            Assert.AreEqual(AntiAliasingType.Fxaa, score.AntiAliasing);
            Assert.IsFalse(score.Effects);
            Assert.IsFalse(score.PostProcessing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DefaultReference_MobileReadsMidAndroid_DesktopReadsPc()
        {
            Assert.AreEqual(ReferenceDevice.MidAndroid, DeviceProfileService.DefaultReference(true));
            Assert.AreEqual(ReferenceDevice.Pc, DeviceProfileService.DefaultReference(false));
        }
    }
}
