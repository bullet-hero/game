using System.Globalization;
using System.Threading;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared.Launch;
using BH.Services.Shared.UI;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // Nothing the parser fails to understand may stop the boot; ignored and reported arguments are asserted
    // too.

    /// <summary> The command-line grammar and what each argument resolves to. </summary>
    public class LaunchArgsParserTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithNoArguments_SelectsNoScreenAndNoTarget()
        {
            var args = LaunchArgsParser.Parse(new string[0]);

            Assert.AreEqual(LaunchScreen.NotSpecified, args.Screen);
            Assert.IsFalse(args.HasLevelTarget);
            Assert.IsEmpty(args.Diagnostics);
        }

        [TestCase("--menu", LaunchScreen.Menu)]
        [TestCase("--editor", LaunchScreen.Editor)]
        [TestCase("--settings", LaunchScreen.Settings)]
        [TestCase("--MENU", LaunchScreen.Menu)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithOneScreenFlag_SelectsThatScreen(string flag, LaunchScreen expected)
        {
            var args = LaunchArgsParser.Parse(new[] { "game.exe", flag });

            Assert.AreEqual(expected, args.Screen);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithTwoDifferentScreenFlags_SelectsNoneAndReports()
        {
            var args = LaunchArgsParser.Parse(new[] { "--menu", "--editor" });

            Assert.AreEqual(LaunchScreen.NotSpecified, args.Screen);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithTheSameScreenFlagTwice_IsNotAConflict()
        {
            var args = LaunchArgsParser.Parse(new[] { "--editor", "--editor" });

            Assert.AreEqual(LaunchScreen.Editor, args.Screen);
            Assert.IsEmpty(args.Diagnostics);
        }

        [TestCase("--level", "5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c")]
        [TestCase("--level=5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c", null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithLevel_TakesTheValueInBothForms(string first, string second)
        {
            var tokens = second == null ? new[] { first } : new[] { first, second };

            var args = LaunchArgsParser.Parse(tokens);

            Assert.IsTrue(args.HasLevelTarget);
            Assert.AreEqual("5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c", args.LevelTarget);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithLevelPathContainingSpaces_KeepsItWhole()
        {
            var args = LaunchArgsParser.Parse(new[] { "--level", @"C:\My Levels\Volcano" });

            Assert.AreEqual(@"C:\My Levels\Volcano", args.LevelTarget);
        }

        [TestCase("--level")]
        [TestCase("--level=")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithLevelMissingItsValue_TakesNoTargetAndReports(string token)
        {
            var args = LaunchArgsParser.Parse(new[] { token });

            Assert.IsFalse(args.HasLevelTarget);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithLevelFollowedByAnotherFlag_DoesNotEatThatFlag()
        {
            var args = LaunchArgsParser.Parse(new[] { "--level", "--editor" });

            Assert.IsFalse(args.HasLevelTarget);
            Assert.AreEqual(LaunchScreen.Editor, args.Screen);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        // Settings is an overlay over the menu rather than a screen of its own, so a level named
        // beside it is still the menu's to resolve - the browser opens under it and Back lands
        // there. The two are not a conflict and neither costs the other anything.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSettingsAndALevel_KeepsBoth()
        {
            var args = LaunchArgsParser.Parse(new[] { "--settings", "--level", "Volcano" });

            Assert.AreEqual(LaunchScreen.Settings, args.Screen);
            Assert.AreEqual("Volcano", args.LevelTarget);
            Assert.IsFalse(args.AutoPlay);
            Assert.IsEmpty(args.Diagnostics);
        }

        [TestCase("--settings", "graphics", SettingsTab.Graphics)]
        [TestCase("--settings", "game-editor", SettingsTab.GameEditor)]
        [TestCase("--settings", "OTHER", SettingsTab.Other)]
        [TestCase("--settings=keybindings", null, SettingsTab.Keybindings)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSettingsAndATab_SelectsThatTab(string flag, string value, SettingsTab expected)
        {
            var args = value == null
                ? LaunchArgsParser.Parse(new[] { flag })
                : LaunchArgsParser.Parse(new[] { flag, value });

            Assert.AreEqual(LaunchScreen.Settings, args.Screen);
            Assert.AreEqual(expected, args.Tab);
            Assert.IsEmpty(args.Diagnostics);
        }

        // A BARE `--settings` IS A COMPLETE REQUEST, not a flag left half-typed, so the value is the
        // one on the command line that may be absent in silence - `--level` with nothing after it is
        // reported and this is not.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSettingsAndNoTab_NamesNoTabAndStaysSilent()
        {
            var args = LaunchArgsParser.Parse(new[] { "game.exe", "--settings" });

            Assert.AreEqual(LaunchScreen.Settings, args.Screen);
            Assert.IsNull(args.Tab);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSettingsAndAnUnknownTab_OpensTheScreenAnywayAndReports()
        {
            var args = LaunchArgsParser.Parse(new[] { "--settings", "nonsense" });

            Assert.AreEqual(LaunchScreen.Settings, args.Screen);
            Assert.IsNull(args.Tab);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        // The tab is taken only when the next token is not an argument itself, exactly as `--level`
        // does - `--settings --level x` must not eat the flag the player did type.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSettingsFollowedByAnotherFlag_DoesNotEatThatFlag()
        {
            var args = LaunchArgsParser.Parse(new[] { "--settings", "--level", "Volcano" });

            Assert.AreEqual(LaunchScreen.Settings, args.Screen);
            Assert.IsNull(args.Tab);
            Assert.AreEqual("Volcano", args.LevelTarget);
            Assert.IsEmpty(args.Diagnostics);
        }

        // The conflict has already said the screen was refused; a second line about the tab would
        // describe one typo twice.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithATabButNoSettingsScreen_DropsTheTab()
        {
            var args = LaunchArgsParser.Parse(new[] { "--settings", "audio", "--editor" });

            Assert.AreEqual(LaunchScreen.NotSpecified, args.Screen);
            Assert.IsNull(args.Tab);
            Assert.AreEqual(1, args.Diagnostics.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSettingsAndARunOption_DropsTheOptionAndReports()
        {
            var args = LaunchArgsParser.Parse(new[] { "--settings", "--lives", "1" });

            Assert.AreEqual(LaunchScreen.Settings, args.Screen);
            Assert.IsNull(args.LifeCount);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithUnknownDoubleDashArgument_IgnoresItAndReports()
        {
            var args = LaunchArgsParser.Parse(new[] { "--menu", "--nonsense", "value" });

            Assert.AreEqual(LaunchScreen.Menu, args.Screen);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        // Unity owns the single dash and a launcher owns the bare tokens. Both arrive on every real
        // launch, so reporting them would make the log useless on exactly the builds that matter.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithUnityAndLauncherArguments_StaysSilent()
        {
            var args = LaunchArgsParser.Parse(new[]
            {
                @"C:\Games\BulletHero.exe", "-screen-width", "1920", "-batchmode", "steam://run",
            });

            Assert.AreEqual(LaunchScreen.NotSpecified, args.Screen);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithGameButNoLevel_SelectsNoScreenAndReports()
        {
            var args = LaunchArgsParser.Parse(new[] { "--game" });

            Assert.AreEqual(LaunchScreen.NotSpecified, args.Screen);
            Assert.IsFalse(args.AutoPlay);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithGameAndLevel_AutoPlays()
        {
            var args = LaunchArgsParser.Parse(new[] { "--game", "--level", "volcano" });

            Assert.AreEqual(LaunchScreen.Game, args.Screen);
            Assert.IsTrue(args.AutoPlay);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_WithEveryRunOption_ReadsThemAll()
        {
            var args = LaunchArgsParser.Parse(new[]
            {
                "--game", "--level", "volcano", "--speed", "1.5", "--lives", "1",
                "--seed", "12345", "--bot", "reflex", "--no-checkpoints",
            });

            Assert.AreEqual(1.5f, args.Speed);
            Assert.AreEqual(1, args.LifeCount);
            Assert.AreEqual(12345, args.Seed);
            Assert.AreEqual(BotKind.Reflex, args.Bot);
            Assert.AreEqual(false, args.UseCheckpoints);
            Assert.IsEmpty(args.Diagnostics);
        }

        // A RUN OPTION LIKE THE REST: it reaches the launch `--game` performs, and nothing else.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_NoCollision_ReachesThePlayerInfoOfAGameLaunchOnly()
        {
            var game = LaunchArgsParser.Parse(new[] { "--game", "--level", "volcano", "--no-collision" });
            Assert.AreEqual(true, game.NoCollision);
            Assert.IsTrue(game.ToPlayerInfo(LaunchSource.Menu).NoCollision);
            Assert.IsEmpty(game.Diagnostics);

            var menu = LaunchArgsParser.Parse(new[] { "--menu", "--no-collision" });
            Assert.IsNull(menu.NoCollision);
            Assert.IsNotEmpty(menu.Diagnostics);

            Assert.IsFalse(LaunchArgsParser.Parse(new[] { "--game", "--level", "volcano" })
                .ToPlayerInfo(LaunchSource.Menu).NoCollision);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithCheckpointsFlag_TurnsThemOn()
        {
            var args = LaunchArgsParser.Parse(new[] { "--game", "--level", "x", "--checkpoints" });

            Assert.AreEqual(true, args.UseCheckpoints);
        }

        // A number typed on a command line is the same text on every machine, so it is read the same
        // way on every machine. Reading it under the current culture makes `--speed 1.5` a parse
        // error on a Russian or German system and nowhere else - the worst kind of platform bug.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_ReadsNumbersInvariantOfTheCurrentCulture()
        {
            var previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");

                var args = LaunchArgsParser.Parse(new[] { "--game", "--level", "x", "--speed", "1.5" });

                Assert.AreEqual(1.5f, args.Speed);
                Assert.IsEmpty(args.Diagnostics);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [TestCase("--speed", "0")]
        [TestCase("--speed", "3")]
        [TestCase("--speed", "-1")]
        [TestCase("--speed", "fast")]
        [TestCase("--lives", "-1")]
        [TestCase("--lives", "17")]
        [TestCase("--lives", "many")]
        [TestCase("--seed", "-5")]
        [TestCase("--bot", "cheater")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_WithAnUnusableRunOption_LeavesItUnsetAndReports(string key, string value)
        {
            var args = LaunchArgsParser.Parse(new[] { "--game", "--level", "x", key, value });

            Assert.IsTrue(args.AutoPlay, "an unusable option must not cancel the launch");
            Assert.IsNull(args.Speed);
            Assert.IsNull(args.LifeCount);
            Assert.IsNull(args.Seed);
            Assert.IsNull(args.Bot);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        // Zero lives IS the immortality option on the level screen, and zero seed IS "unpinned" -
        // both are ordinary values a player can pick, so neither may be rejected as out of range.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_TakesTheZeroThatMeansSomething()
        {
            var args = LaunchArgsParser.Parse(new[]
                { "--game", "--level", "x", "--lives", "0", "--seed", "0" });

            Assert.AreEqual(0, args.LifeCount);
            Assert.AreEqual(0, args.Seed);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithRunOptionsButNoGame_IgnoresThemAndReports()
        {
            var args = LaunchArgsParser.Parse(new[] { "--level", "x", "--speed", "1.5" });

            Assert.IsNull(args.Speed);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        [TestCase("on", true)]
        [TestCase("off", false)]
        [TestCase("OFF", false)]
        [TestCase("--autosave=on", true)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithAutosave_ReadsIt(string text, bool expected)
        {
            var tokens = text.StartsWith("--")
                ? new[] { "--editor", text }
                : new[] { "--editor", "--autosave", text };

            var args = LaunchArgsParser.Parse(tokens);

            Assert.AreEqual(expected, args.Autosave);
            Assert.IsEmpty(args.Diagnostics);
        }

        [TestCase("maybe")]
        [TestCase("1")]
        [TestCase("true")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithAnUnusableAutosave_LeavesItUnsetAndReports(string text)
        {
            var args = LaunchArgsParser.Parse(new[] { "--editor", "--autosave", text });

            Assert.IsNull(args.Autosave);
            Assert.IsNotEmpty(args.Diagnostics);
        }

        // The one argument that is NOT a run option, so the rule blanking those on any screen but
        // `--game` must not reach it - autosave belongs to the editor, which is the screen it is
        // most often typed beside.
        [TestCase("--editor")]
        [TestCase("--menu")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithAutosaveOutsideGame_KeepsItAndSaysNothing(string screen)
        {
            var args = LaunchArgsParser.Parse(new[] { screen, "--autosave", "off" });

            Assert.IsFalse(args.Autosave);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSuppressGameSavesAlone_SetsItAndSaysNothing()
        {
            var args = LaunchArgsParser.Parse(new[] { "--suppress-game-saves" });

            Assert.IsTrue(args.SuppressGameSaves);
            Assert.AreEqual(LaunchScreen.NotSpecified, args.Screen);
            Assert.IsEmpty(args.Diagnostics);
        }

        // Exempt from the run-option blanking exactly as autosave is: it answers the PROCESS, so no
        // screen argument - including the ones that blank every run option - may drop it.
        [TestCase("--menu")]
        [TestCase("--editor")]
        [TestCase("--settings")]
        [TestCase("--game")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithSuppressGameSavesBesideEveryScreen_KeepsIt(string screen)
        {
            var args = LaunchArgsParser.Parse(new[] { screen, "--level", "x", "--suppress-game-saves" });

            Assert.IsTrue(args.SuppressGameSaves);
            foreach (var line in args.Diagnostics)
                StringAssert.DoesNotContain("suppress", line, "the flag was reported as something to ignore");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithoutSuppressGameSaves_LeavesItOff()
        {
            Assert.IsFalse(LaunchArgsParser.Parse(new[] { "--editor" }).SuppressGameSaves);
        }

        // NEVER WRITTEN BACK: the flag lives on LaunchArgs and nowhere in the settings model, so there
        // is no member of UserSettings a later save could carry it in. Asserted on the serialized
        // settings rather than on the type, because a key is what would reach the file.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SuppressGameSaves_IsNotPartOfTheSettingsFile()
        {
            var json = new BH.SDK.Serialization.SerializationService().SerializeData(new BH.SDK.Models.UserSettings());

            StringAssert.DoesNotContain("suppress", json.ToLowerInvariant());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithNoAutosave_LeavesItForTheSettingToAnswer()
        {
            var args = LaunchArgsParser.Parse(new[] { "--editor" });

            Assert.IsNull(args.Autosave);
        }

        // The Editor override arrives as ONE line an author typed, where the OS has not already
        // split anything - so the quotes have to survive, or no path with a space in it can be
        // tested without building the game.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Split_KeepsAQuotedValueWhole()
        {
            var tokens = LaunchArgsParser.Split("--game --level \"C:\\My Levels\\Volcano\" --lives 1");

            Assert.AreEqual(new[] { "--game", "--level", @"C:\My Levels\Volcano", "--lives", "1" },
                tokens);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("    ")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Split_WithNothingTyped_ProducesNoTokens(string line)
        {
            Assert.IsEmpty(LaunchArgsParser.Split(line));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Split_CollapsesRepeatedWhitespace()
        {
            Assert.AreEqual(new[] { "--menu" }, LaunchArgsParser.Split("   --menu\t "));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToPlayerInfo_FillsEveryAbsentOptionFromTheDefaultLaunch()
        {
            var args = LaunchArgsParser.Parse(new[] { "--game", "--level", "x", "--lives", "1" });
            var expected = LevelPlayerInfo.Default;

            var info = args.ToPlayerInfo(LaunchSource.Menu);

            Assert.AreEqual(1, info.LifeCount);
            Assert.AreEqual(expected.Speed, info.Speed);
            Assert.AreEqual(expected.Seed, info.Seed);
            Assert.AreEqual(expected.Bot, info.Bot);
            Assert.AreEqual(expected.UseCheckpoints, info.UseCheckpoints);
            Assert.AreEqual(LaunchSource.Menu, info.LaunchSource);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_FrameStatsBesideTheEditor_SurvivesTheRunOptionBlanking()
        {
            // The comparison it exists for opens the editor and the game in one session, so the
            // blanking that drops run options off a non-game launch must not take it with them.
            var args = LaunchArgsParser.Parse(new[] { "--editor", "--frame-stats" });

            Assert.AreEqual(LaunchScreen.Editor, args.Screen);
            Assert.IsTrue(args.FrameStats);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_WithoutFrameStats_LeavesItOff()
        {
            Assert.IsFalse(LaunchArgsParser.Parse(new[] { "--menu" }).FrameStats);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_FrameStatsWindows_TurnsOnFrameStatsToo()
        {
            var args = LaunchArgsParser.Parse(new[] { "--game", "--level", "maze", "--frame-stats-windows" });

            Assert.IsTrue(args.FrameStatsWindows);
            Assert.IsTrue(args.FrameStats);
            Assert.IsEmpty(args.Diagnostics);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_FrameStatsAlone_LeavesTheWindowsOff()
        {
            Assert.IsFalse(LaunchArgsParser.Parse(new[] { "--frame-stats" }).FrameStatsWindows);
        }
    }
}
