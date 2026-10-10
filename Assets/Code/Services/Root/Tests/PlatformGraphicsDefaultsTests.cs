using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // A phone defaulting to MSAA runs at 40-50 fps: GameSavesFlow.ApplyPlatformGraphics.

    public class PlatformGraphicsDefaultsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Mobile_DefaultsToNone_AndKeepsTheMsaaCount()
        {
            var graphics = new GraphicsSettings();
            var msaa = graphics.AntiAliasing.MSAA;

            GameSavesFlow.ApplyPlatformGraphics(graphics, PlatformKind.Mobile);

            Assert.AreEqual(AntiAliasingType.None, graphics.AntiAliasing.Type);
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