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
    // HOW LONG A LEVEL TAKES TO OPEN, AND NOTHING ELSE. BotCorpusTests answers whether the bot
    // clears a level and pays a whole playthrough for the answer, which is minutes; this stops the
    // moment the level is up. That difference is what makes it usable as an iteration loop on load
    // time, which is what Docs/issues/LOADING_VOLCANO_HANDOFF.md needed and did not have.
    //
    // It goes through the REAL composition for the same reason BotCorpusTests does - a load is the
    // scope swap, the loader, the registries and the LevelState build together, and each of the four
    // was already measured in isolation without explaining the total. LoadingScreenService prints
    // the per-stage breakdown to the console on its own; this prints the wall clock the player
    // actually waits, which is the number the stages have to add up to.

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

        // UNLOADED IN TEARDOWN, ON EVERY PATH, exactly as BotCorpusTests does it and for the same
        // reason: a screen still live when the scene is destroyed tears down in the wrong order, and
        // ViewManager.Clear walks a VisualElement tree Unity has already released. Ignoring the log
        // was not enough - the flag is cleared here, and the scene dies AFTER that, so the exception
        // escaped into whichever case ran next.
        private ScopeManager _scopes;

        // THE PEAK IS THE NUMBER THAT MATTERS, AND IT IS NOT VISIBLE ANYWHERE ELSE. What the editor
        // prints on an UnloadUnusedAssets is whatever it happened to be holding at that moment, which
        // is minutes away from the load it is being blamed on; a corpus run that ends 22 GB above
        // where it started says nothing about whether that was one transient spike or a residue. So
        // every frame of every wait samples, and what is reported is start / peak / end.
        private MemoryProbe _peak;
        private bool _sampling;


        // A screen torn down at the end of a PlayMode run walks a VisualElement tree Unity has
        // already released, which surfaces as an unhandled NullReferenceException out of
        // ViewManager.Clear and would fail this fixture for something it does not measure. It is a
        // shutdown-ordering matter of its own (see ScopeManager's header on Application.quitting),
        // not a load-time one.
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

        // THE HARNESS TIMEOUT HAS TO OUTLAST THE WAITS, OR NO WAIT CAN EVER REPORT ITSELF. Unity's
        // default is 180 000 ms, which is EXACTLY SetupSeconds - so the first wait that stalls burns
        // the whole budget, the harness kills the case at the same instant WaitFor would have failed
        // it, and what lands in the results is "Timeout value of 180000 ms was exceeded" rather than
        // the name of the thing that never happened. Measured: all five cases reported that and
        // nothing else, while their own output showed the load had already succeeded.
        //
        // FOUR WAITS OF SetupSeconds EACH is the worst case this bounds, so the ceiling is generous
        // rather than tuned - the same shape as BotCorpusTests' own 30 minutes.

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

            // THE SCOPE EXISTS BEFORE ITS CONTAINER DOES, and resolving in the same frame the scene
            // loaded is what broke every case in this assembly at once. RootScope.Awake builds the
            // app's one PanelRenderer from Root.uxml and WAITS for its tree before calling Build(),
            // so for the first frame or two after a scene load LifetimeScope.Find returns a live
            // scope whose Container is still null - and Resolve on a null resolver is a
            // NullReferenceException thrown from inside VContainer, which names neither the scope nor
            // the reason.
            //
            // Waiting for the container rather than for RootEnabled: RootEnabled is set by
            // RootEntryPoint, which is itself resolved out of the container, so it cannot be the
            // thing that says the container is ready.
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

            // SETTLED, NOT JUST ASKED FOR. The next case's LoadSceneAsync destroys this root scope,
            // and a screen swap still in flight is then torn down against a VisualElement tree Unity
            // has already released - which arrives as an unhandled NullReferenceException at the
            // START of the next case and fails it for something the previous one did.
            // WHICH LEVEL WENT AWAY, NOT WHETHER ANY LEVEL IS UP - the same correction the incoming
            // wait above already carries, which this one was missing. The menu runs a level of its
            // own for its background arena, so `Load("Menu")` disposes this case's level and then
            // INITIALIZES the arena's, and `!playerService.IsInitialized` is false again within a
            // frame or two of becoming true. Measured: all five cases sat here until the harness
            // killed them, with the load they actually measure already reported.
            //
            // A null Level is a legal answer too, since the arena is a setting a player can turn off.
            var mine = gameData.Level;

            scopes.Load("Menu");
            yield return WaitFor(() => !ReferenceEquals(gameData.Level, mine), SetupSeconds,
                "this case's own level to unload");
            for (var frame = 0; frame < SettleFrames; frame++) yield return null;

            _sampling = false;

            // COLLECTED BEFORE THE LAST READING, and only this one is. A managed heap that has not
            // been asked to collect says nothing about what the level RETAINS - which is the whole
            // question a residue is - while collecting inside the loop would change the very timing
            // being measured.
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