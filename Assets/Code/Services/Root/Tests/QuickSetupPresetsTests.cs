using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // THREE PROPERTIES MAKE THE SCREEN HONEST, and each one fails silently in the UI: a preset that
    // does not match what it just wrote shows Custom the moment it is pressed; a fresh install that
    // matches no preset opens Quick Setup with nothing selected; and an axis that writes another
    // axis' field makes pressing one row visibly un-press another.
    public class QuickSetupPresetsTests
    {
        private static readonly PlatformKind[] Platforms = { PlatformKind.Desktop, PlatformKind.Mobile };

        private static UserSettings Fresh(PlatformKind platform)
        {
            var settings = new UserSettings { Controls = InputPlatformRules.BuildDefaultControls(platform) };
            GameSavesFlow.ApplyPlatformGraphics(settings.Graphics, platform);
            return settings;
        }

        private static IEnumerable<IReadOnlyList<QuickSetupPreset>> Rows(PlatformKind platform)
        {
            yield return QuickSetupPresets.Performance(platform);
            yield return QuickSetupPresets.Comfort();
        }

        [TestCase(PlatformKind.Desktop)]
        [TestCase(PlatformKind.Mobile)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryPreset_MatchesWhatItWrote(PlatformKind platform)
        {
            foreach (var row in Rows(platform))
            foreach (var preset in row)
            {
                var settings = Fresh(platform);
                preset.Apply(settings);

                Assert.IsTrue(preset.Matches(settings), $"{platform}/{preset.Id}");
                Assert.AreEqual(preset, row[QuickSetupPresets.IndexOfMatch(row, settings)],
                    $"{platform}/{preset.Id} is shadowed by an earlier preset");
            }
        }

        [TestCase(PlatformKind.Desktop)]
        [TestCase(PlatformKind.Mobile)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AFreshInstall_MatchesExactlyTheDefaultPreset(PlatformKind platform)
        {
            var settings = Fresh(platform);

            foreach (var row in Rows(platform))
            {
                var index = QuickSetupPresets.IndexOfMatch(row, settings);
                Assert.GreaterOrEqual(index, 0, $"{platform}: {row[0].CaptionKey} row matches nothing");
                Assert.IsTrue(row[index].IsDefault, $"{platform}: {row[index].Id} matched instead of the default");

                var defaults = 0;
                foreach (var preset in row)
                    if (preset.IsDefault) defaults++;
                Assert.AreEqual(1, defaults, $"{platform}: {row[0].CaptionKey}");
            }
        }

        [TestCase(PlatformKind.Desktop)]
        [TestCase(PlatformKind.Mobile)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ApplyingOneAxis_NeverMovesAnother(PlatformKind platform)
        {
            var rows = new List<IReadOnlyList<QuickSetupPreset>>(Rows(platform));

            for (var r = 0; r < rows.Count; r++)
            foreach (var preset in rows[r])
            {
                var settings = Fresh(platform);
                var before = new int[rows.Count];
                for (var o = 0; o < rows.Count; o++) before[o] = QuickSetupPresets.IndexOfMatch(rows[o], settings);

                preset.Apply(settings);

                for (var o = 0; o < rows.Count; o++)
                {
                    if (o == r) continue;
                    Assert.AreEqual(before[o], QuickSetupPresets.IndexOfMatch(rows[o], settings),
                        $"{platform}/{preset.Id} moved row {o}");
                }
            }
        }

        // Minimum turns off post-processing, the master switch the Comfort effects sit under - so a
        // Comfort answer that wrote that switch back on would silently un-press Minimum.
        [TestCase(PlatformKind.Desktop)]
        [TestCase(PlatformKind.Mobile)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Minimum_TurnsTheCostlySwitchesOff_AndSurvivesEveryComfortAnswer(PlatformKind platform)
        {
            var performance = QuickSetupPresets.Performance(platform);
            var minimum = performance[0];
            Assert.AreEqual("minimum", minimum.Id);

            foreach (var comfort in QuickSetupPresets.Comfort())
            {
                var settings = Fresh(platform);
                minimum.Apply(settings);

                Assert.IsFalse(settings.Graphics.Effects.Render);
                Assert.IsFalse(settings.Graphics.PostProcessing.Render);
                Assert.AreEqual(TextureSizeLimit.Side512, settings.Graphics.Textures.SizeLimit);

                comfort.Apply(settings);
                Assert.IsTrue(minimum.Matches(settings), $"{platform}/{comfort.Id}");
            }
        }

        // A preset buys frames by lowering what one costs, never by capping how many there are.
        [TestCase(PlatformKind.Desktop)]
        [TestCase(PlatformKind.Mobile)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryPerformancePreset_RunsAtTheScreensRate(PlatformKind platform)
        {
            foreach (var preset in QuickSetupPresets.Performance(platform))
            {
                var settings = Fresh(platform);
                settings.Graphics.FpsTarget = FramerateTarget.Fixed;
                preset.Apply(settings);

                Assert.AreEqual(FramerateTarget.ScreenHz, settings.Graphics.FpsTarget, $"{platform}/{preset.Id}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AHandEditedValue_ReadsAsCustom()
        {
            foreach (var platform in Platforms)
            {
                var settings = Fresh(platform);
                settings.Graphics.Textures.SizeLimit = TextureSizeLimit.Unlimited;

                Assert.AreEqual(-1, QuickSetupPresets.IndexOfMatch(QuickSetupPresets.Performance(platform), settings));
            }
        }
    }
}
