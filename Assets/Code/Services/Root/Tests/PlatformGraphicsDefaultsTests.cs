using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // A PHONE THAT DEFAULTS TO MSAA RUNS AT 40-50 FPS, which is why this default is pinned rather than
    // left to a glance at the settings screen: the offscreen level target multisamples the whole frame
    // under MSAA (`GameSavesFlow.ApplyPlatformGraphics`), and nothing on a desktop would show a
    // regression here.

    public class PlatformGraphicsDefaultsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Mobile_DefaultsToFxaa_AndKeepsTheMsaaCount()
        {
            var graphics = new GraphicsSettings();
            var msaa = graphics.AntiAliasing.MSAA;

            GameSavesFlow.ApplyPlatformGraphics(graphics, PlatformKind.Mobile);

            Assert.AreEqual(AntiAliasingType.Fxaa, graphics.AntiAliasing.Type);
            Assert.AreEqual(msaa, graphics.AntiAliasing.MSAA);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Desktop_KeepsTheModelsMsaa()
        {
            var graphics = new GraphicsSettings();

            GameSavesFlow.ApplyPlatformGraphics(graphics, PlatformKind.Desktop);

            Assert.AreEqual(AntiAliasingType.Msaa, graphics.AntiAliasing.Type);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NullGraphics_IsIgnored()
        {
            Assert.DoesNotThrow(() => GameSavesFlow.ApplyPlatformGraphics(null, PlatformKind.Mobile));
        }
    }
}
