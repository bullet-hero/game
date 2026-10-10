using System;
using System.Collections;
using System.Diagnostics;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace BH.Services.Game.Tests
{
    // How long a level takes to open, and nothing else: it stops when the level is up, through the REAL
    // composition. LoadingScreenService prints the stages; this prints the wall clock the player waits.

    public class CorpusLoadTimeTests
    {
        /// <summary> Bounded in REAL seconds rather than frames, for the reason BotCorpusTests'
        /// own SetupSeconds records: a frame costs whatever the machine takes. </summary>
        private const float SetupSeconds = 180f;

        /// <summary> Frames given to the menu swap after the level is unloaded, so the incoming
        /// screen's panel exists rather than being half-built when the case ends. </summary>
        private const int SettleFrames = 10;

        private BotCorpusCase _staged;
        private bool _hasStaged;

        // Unloaded in TearDown on every path, as BotCorpusTests does, or the error hits the next case.
        private ScopeManager _scopes;

        // The peak is the number that matters (start / peak / end), sampled on every frame of every wait.
        private MemoryProbe _peak;
        private bool _sampling;


        // A screen torn down at the end of a PlayMode run throws out of ViewManager.Clear; shutdown noise.
        [SetUp]
        public void IgnoreTeardownNoise()
        {
            LogAssert.ignoreFailingMessages = true;
            _sampling = false;
            _scopes = null;
        }

        [TearDown]
        public void Unstage()
        {
            if (_scopes != null)
            {
                _scopes.Unload();
                _scopes = null;
            }

            LogAssert.ignoreFailingMessages = false;

            if (!_hasStaged) return;
            BotCorpus.Unstage(_staged);
            _hasStaged = false;
        }

        // The harness timeout must outlast the waits (four of SetupSeconds), or the 180 s default kills the
        // case first and the result names no wait.

        [UnityTest]
        [TestCaseSource(typeof(BotCorpus), nameof(BotCorpus.Levels))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        [Timeout(900000)]
        public IEnumerator Corpus_Level_OpensWithinTheSetupBudget(BotCorpusCase level)
        {
            if (level.IsEmpty)
            {
                TestContext.WriteLine(
                    $"No levels in {BotCorpus.Root.FullName} - drop a level folder in to add a case.");
                yield break;
            }

            var staged = BotCorpus.Stage(level);
            _staged = level;
            _hasStaged = true;

            yield return SceneManager.LoadSceneAsync("Game");

            var root = LifetimeScope.Find<RootScope>();
            Assert.IsNotNull(root, "the Game scene must carry the root scope");

            // The scope exists before its container: wait on root.Container, not on RootEnabled (see
            // BotCorpusTests).
            yield return WaitFor(() => root.Container != null, SetupSeconds,
                "the root scope to build its container");

            var container = root.Container;
            var gameData = container.Resolve<GameData>();
            var playerService = container.Resolve<PlayerService>();
            var loader = container.Resolve<LevelLoaderService>();
            var scopes = container.Resolve<ScopeManager>();
            _scopes = scopes;

            yield return WaitFor(() => gameData.RootEnabled, SetupSeconds, "the root to boot");
            Application.targetFrameRate = -1;

            var meta = default(LevelMetaInfo);
            yield return loader.LoadMetaInfo(LevelLocation.OfDirectory(staged))
                .ToCoroutine(loaded => meta = loaded);
            Assert.IsNotNull(meta.Meta, $"'{level.Name}' has no readable metadata");
            gameData.SetMeta(meta);
            gameData.SetPlayerInfo(new LevelPlayerInfo(false, BotKind.Reflex, 3, 1f, 1234,
                LaunchSource.Menu));

            // SAMPLED FROM HERE, NOT FROM THE TOP OF THE CASE. Everything above is the scene, the
            // root scope and the metadata - the same for every level - and folding it in would put a
            // constant into a number whose whole purpose is to scale with the level.
            var baseline = MemoryProbe.Take();
            _peak = baseline;
            _sampling = true;

            // WHICH LEVEL, NOT WHETHER ANY LEVEL - see BotCorpusTests for the whole of it. The menu
            // background now runs a level of its own, so both flags are already true here and the
            // wait would return on the OUTGOING level, timing a load that had not started.
            var outgoing = gameData.Level;

            var watch = Stopwatch.StartNew();
            scopes.Load("Game");

            yield return WaitFor(
                () => playerService.IsInitialized && playerService.IsStarted
                                                  && gameData.Level != null &&
                                                  !ReferenceEquals(gameData.Level, outgoing),
                SetupSeconds, "this case's own level to start");
            watch.Stop();

            var opened = MemoryProbe.Take();

            TestContext.WriteLine(
                $"[load] '{level.Name}' opened in {watch.Elapsed.TotalSeconds:0.00} s " +
                $"({gameData.Level.Game.Objects.Count} objects)");

            // Settled, not just asked for: a swap in flight is torn down against a released tree in the next
            // case. Wait for which level went away: the menu's arena initializes its own level. A null Level
            // is legal too (the arena can be off).
            var mine = gameData.Level;

            scopes.Load("Menu");
            yield return WaitFor(() => !ReferenceEquals(gameData.Level, mine), SetupSeconds,
                "this case's own level to unload");
            for (var frame = 0; frame < SettleFrames; frame++) yield return null;

            _sampling = false;

            // Collected before the last reading only: collecting in the loop would change the timing.
            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var unloaded = MemoryProbe.Take();

            TestContext.WriteLine(MemoryProbe.Report(level.Name, baseline, opened, _peak, unloaded));
        }

        private IEnumerator WaitFor(Func<bool> condition, float seconds, string what)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_sampling) _peak = MemoryProbe.Max(_peak, MemoryProbe.Take());
                if (condition()) yield break;
                yield return null;
            }

            Assert.Fail($"timed out after {seconds:0} s waiting for {what}");
        }
    }
}