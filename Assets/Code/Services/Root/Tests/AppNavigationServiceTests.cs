using System;
using BH.SDK.Agent;
using BH.Services.Root.Services;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Launch;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    /// <summary> AppNavigationService.Check: what a navigation over MCP refuses before any screen moves.
    /// </summary>
    public class AppNavigationServiceTests
    {
        private static LaunchArgs Parse(string line) => LaunchArgsParser.Parse(LaunchArgsParser.Split(line));

        private static string CodeOf(TestDelegate check) => Assert.Throws<AgentException>(check).Code;

        [TestCase("--autosave off")]
        [TestCase("--editor --suppress-game-saves")]
        [TestCase("--menu --frame-stats")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AProcessSwitch_IsRefused(string line)
        {
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AppNavigationService.Check(Parse(line), false, false, Array.Empty<Action>())));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASwapOrASaveInFlight_IsBusy(bool swapping, bool busy)
        {
            Assert.AreEqual(AgentErrorCode.Busy,
                CodeOf(() => AppNavigationService.Check(Parse("--editor"), swapping, busy, Array.Empty<Action>())));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AGuardsRefusal_PassesThrough()
        {
            Action guard = () => throw new AgentException(AgentErrorCode.UnsavedChanges, "unsaved");

            Assert.AreEqual(AgentErrorCode.UnsavedChanges,
                CodeOf(() => AppNavigationService.Check(Parse("--menu"), false, false, new[] { guard })));
        }

        [TestCase("")]
        [TestCase("--editor --level x")]
        [TestCase("--level x --game --lives 1 --bot reflex")]
        [TestCase("--settings graphics")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACleanLine_Passes(string line)
        {
            var guarded = 0;
            Action guard = () => guarded++;

            Assert.DoesNotThrow(() => AppNavigationService.Check(Parse(line), false, false, new[] { guard }));
            Assert.AreEqual(1, guarded);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ADisposedGuard_IsNotAskedAgain()
        {
            var service = new AppNavigationService(null, null, null);
            var asked = 0;

            service.AddLeaveGuard(() => asked++).Dispose();
            var kept = service.AddLeaveGuard(() => asked += 10);

            Assert.AreEqual(1, service.GuardCount);
            kept.Dispose();
            Assert.AreEqual(0, service.GuardCount);
            Assert.AreEqual(0, asked);
        }
    }
}
