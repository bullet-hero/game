using System.Collections.Generic;
using System.Collections;
using System.Text;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Models;
using BH.GamePlayer;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Root;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Random = UnityEngine.Random;
using UniRx;
using Unity.Mathematics;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine;
using VContainer.Unity;
using VContainer;

namespace BH.Services.Game.Tests
{
    // THE ONE QUESTION THIS SUITE ASKS: does the bot get through this level without being touched?
    //
    // It is a CORPUS suite rather than a unit one, and the difference is where the cases come from.
    // Every rule the bot follows has a hand-built grid behind it in GamePlayer.Tests; what those
    // cannot cover is that an author's imagination is larger than the rule set, and the only honest
    // answer to that is to keep the levels that broke it. A level goes into Assets/Tests~/BotCorpus
    // the day the bot fails on it, and from then on it is a named case that must stay green.
    //
    // It runs the REAL composition - the Game scene, the root scope, ScopeManager, the Game scope,
    // PlayerService, the same avatar service the player drives - because a regression from the wild
    // arrives through that graph and a hand-built double would not have it. The scene is three
    // objects, so this costs almost nothing.
    //
    // Determinism is bought with Time.captureDeltaTime and a pinned seed, and it is not a nicety:
    // the bot's own horizon SHRINKS when frames get long (ReflexBotSettings.MaxBuildsPerTick), so a suite
    // running at whatever framerate the editor felt like would be testing a different, weaker bot on
    // every machine - and would flake. Everything that moves the level or the avatar reads exactly
    // one clock (PlayerService.ProcessTime's Time.deltaTime), which is what makes one setting enough.
    //
    // Category is 5_extreme, so this is deliberately OUT of the default cheap run. It is minutes of
    // wall clock by construction: a level takes as many ticks to play as it takes frames to hold.

    /// <summary>
    /// Levels the bot must clear untouched, one test per folder in <see cref="BotCorpus"/>.
    /// </summary>
    public class BotCorpusTests
    {
        /// <summary> Fixed simulation step. 60 is what the tuning was done against, and what
        /// ReflexBotSettings' one-build-per-tick sizing assumes. </summary>
        private const float Step = 1f / 60f;


        // MORE LIVES THAN THE LEVEL CAN SPEND, AND THE REASON IS MEASUREMENT RATHER THAN MERCY.
        // The pass criterion has not moved a millimetre - one hit fails the case - but a run that
        // STOPS at the first hit reports a single number, the frame it died on, and that number is a
        // chaotic function of the run's own first few ticks: three builds of this bot cleared 12,0%,
        // 48,0% and 56,9% of volcano while differing by changes that were neutral by construction,
        // and all three had already diverged by tick 60. Comparing configurations on it is comparing
        // noise.
        //
        // Playing the whole level and counting every hit gives an average over the level instead of
        // one sample from it, and "eleven hits" against "three" is a comparison that survives the
        // chaos the first-hit frame does not. Three lives would end the run at the third one.

        /// <summary> Lives the run is given - enough that the level ends the run, never a death. </summary>
        private const int Lives = 999;

        // STILL RESTATED, and now for the only reason left. It used to be unreachable - the number
        // lived on a ScriptableObject outside this scope's graph - and it is an AvatarRules constant
        // now, so it could simply be read. It is not: a corpus run only means something against runs
        // it can be compared with, and a test that silently followed a retuned number would compare
        // this month's run with last month's under two different rules and report the difference as
        // the bot. If AvatarRules.DamageTimeout ever moves, this fails, and re-baselining the corpus
        // is the work that failure is asking for.

        /// <summary> Seconds between distinct damaging events, mirroring
        /// <see cref="BH.SDK.Rules.AvatarRules.DamageTimeout"/> at the value the corpus was baselined
        /// against. </summary>
        private const float DamageTimeout = 1f;

        // IN REAL SECONDS, NOT IN FRAMES, and that distinction is the whole of it. Everything waited
        // for here is asynchronous WORK - a panel being built, sixteen megabytes of level being parsed -
        // and once Time.captureDeltaTime is set a frame costs whatever the machine takes rather than
        // a sixtieth of a second. A frame budget therefore measures nothing: volcano burned 1200 of
        // them in six seconds and was declared hung while it was still reading its own file.

        /// <summary> How long to wait for a scope or a level to come up. </summary>
        // REAL SECONDS, AND GENEROUS BECAUSE A BOT MAY HAVE WORK TO DO BEFORE THE RUN. The warm
        // bot bakes a route first - two whole passes over the level - and that happens inside the
        // window this bounds. It is a ceiling on a hang, not a budget anything is tuned against; the
        // per-case [Timeout] is what actually bounds the test.
        private const float SetupSeconds = 900f;

        /// <summary> Slack on top of the level's own length before the run is called hung. </summary>
        private const int OverrunFrameBudget = 600;

        /// <summary> What UnityEngine.Random is pinned to. Any value; it only has to be the same one
        /// every run. </summary>
        private const int RandomSeed = 20260826;

        private Random.State _randomState;
        private float _captureDeltaTime;
        private int _targetFrameRate;
        private float _timeScale;
        private bool _runInBackground;

        private BotCorpusCase _staged;
        private bool _hasStaged;

        // UNLOADED IN TEARDOWN, ON EVERY PATH. A screen left live when the scene is destroyed tears
        // down in the wrong order: LifetimeScope.OnDestroy disposes the root, which disposes
        // ScopeManager, which unloads the screen - by which time the panel's resources are already
        // released and every view touching style.display throws. ScopeManager.Dispose' own header
        // records that hazard; it is only reachable here because a test destroys the scene while a
        // screen is up, which the game itself never does.
        //
        // It has to be a FIELD rather than the end of the test body, because a failing case leaves
        // through Assert.Fail and would skip it - and then the NEXT case fails with an exception that
        // has nothing to do with what it was testing.
        private ScopeManager _scopes;

        // THE SEED THAT IS NOT THE LEVEL'S. LevelPlayerInfo.Seed pins everything the ENGINE draws -
        // that machinery is addressed rather than sequential and needs no help. What it does not cover
        // is UnityEngine.Random, which the avatar still uses on the simulation path (AvatarController's
        // blink timer, and the knockback bearing when a collision resolves to a degenerate direction).
        //
        // Left unpinned it makes a corpus run UNREPRODUCIBLE, and a corpus run is a chaotic function of
        // its own early frames: two behaviourally identical builds cleared 54% and 13% of weathergirl
        // before this was noticed, and an hour of conclusions drawn by comparing single runs had to be
        // thrown away. A number nobody can reproduce is not a measurement.

        [SetUp]
        public void RememberTiming()
        {
            _scopes = null;
            _randomState = Random.state;
            Random.InitState(RandomSeed);

            _captureDeltaTime = Time.captureDeltaTime;
            _targetFrameRate = Application.targetFrameRate;
            _timeScale = Time.timeScale;

            // OR THE COST NUMBERS MEASURE THE WINDOW MANAGER. An unfocused Editor throttles Play
            // mode, and these runs happen in the ParrelSync clone, which is unfocused by definition -
            // it exists so a four-minute corpus run does not lock the Editor the author is using.
            //
            // The hit count survives that (the clock is captureDeltaTime, so the SIMULATION does not
            // care), but the per-tick MAXIMUM of every cost does not: measured throttled, this job's
            // maximum tripled under a change that can only skip work, while its mean stayed put. That
            // is the throttle showing up as job-dispatch latency, and it made the millisecond budget
            // unmeasurable - see Docs/Bots/README.md.
            //
            // It belongs here rather than in a Player Setting for the same reason muting the audio
            // does: it is what this harness needs to be a measurement, and it is restored in TearDown.
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
        }

        [TearDown]
        public void RestoreTiming()
        {
            if (_scopes != null)
            {
                _scopes.Unload();
                _scopes = null;
            }

            Random.state = _randomState;
            Time.captureDeltaTime = _captureDeltaTime;
            Application.targetFrameRate = _targetFrameRate;
            Time.timeScale = _timeScale;
            Application.runInBackground = _runInBackground;

            if (!_hasStaged) return;
            BotCorpus.Unstage(_staged);
            _hasStaged = false;
        }

        // NUnit's own default is 180 s and a corpus case legitimately runs longer: the level is 259 s
        // of level time, and while the fixed step frees the run from the wall clock it does not make
        // the machine faster than the content. A bot that survives deep into a level is exactly the
        // case this would cut off, so the budget is generous and the run's OWN frame budget is what
        // catches a genuine hang.
        [UnityTest]
        [Timeout(1800000)]
        [TestCaseSource(typeof(BotCorpus), nameof(BotCorpus.Cases))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public IEnumerator Corpus_Level_IsClearedWithoutDamage(BotCorpusCase level, int seed,
            BotCorpusBot bot)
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
            TestContext.WriteLine($"[corpus] staged '{level.Name}' at {staged.FullName}");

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
            var playData = container.Resolve<PlayData>();
            var playerService = container.Resolve<PlayerService>();
            var botService = container.Resolve<BotService>();
            var player = container.Resolve<LevelPlayer>();
            var loader = container.Resolve<LevelLoaderService>();
            var scopes = container.Resolve<ScopeManager>();
            _scopes = scopes;

            yield return WaitFor(() => gameData.RootEnabled, SetupSeconds, "the root to boot");
            Application.targetFrameRate = -1;

            // BEFORE THE LEVEL IS LOADED, NOT AFTER IT STARTS. Playback begins the instant InitLevel
            // returns, so any frame between that and this one advances the level by a REAL delta - and
            // how many such frames there are depends on how long the machine took to parse a 16 MB
            // file. Two runs of identical code cleared 45.5% and 38.8% of weathergirl on that alone,
            // which is a whole class of conclusion drawn and thrown away.
            //
            // It was moved after the wait to stop volcano being declared hung; the waits are bounded in
            // real seconds now, which is the fix that actually addresses that.
            Time.captureDeltaTime = Step;

            var meta = default(LevelMetaInfo);
            yield return loader.LoadMetaInfo(LevelLocation.OfDirectory(staged))
                .ToCoroutine(loaded => meta = loaded);
            Assert.IsNotNull(meta.Meta, $"'{level.Name}' has no readable metadata");
            gameData.SetMeta(meta);

            // THE LAUNCH COMES FROM THE AXIS, NOT FROM A CONSTANT, and that is the whole of the
            // no-prediction case: ReflexBotDriver.ProfileFor reads the profile off the launch, so a
            // case naming LaunchSource.MenuBackground plays the reflex bot exactly as the menu's own
            // arena does - one ring slot, the live frame, no future.
            gameData.SetPlayerInfo(new LevelPlayerInfo(false, bot.Kind, Lives, 1f, seed,
                bot.Launch));

            // Nothing here changes what collides - it takes the parts of a frame that only exist to
            // be looked at and listened to out of the loop. The audio one is not just speed: an
            // AudioSource's own clock does not follow captureDeltaTime, so a playing track would
            // diverge from the level and be re-seeked every single frame.
            player.AudioMuted = true;
            player.EffectsActive = false;
            player.PostProcessingActive = false;

            var hits = new List<BotHit>();
            var trace = new BotRunTrace();
            string firstTail = null;

            // DEBOUNCED EXACTLY AS THE GAME DEBOUNCES IT. IsCollided fires every frame the avatar
            // overlaps something, so a bot that ends up inside a wall would report one "hit" per
            // frame and the count would measure time spent inside colliders rather than damage taken.
            // AvatarRules.DamageTimeout is what the game answers that with, and one damaging event
            // per second is what a player loses a life to.
            var lastHit = float.NegativeInfinity;

            using (player.OverlapDetectionProvider.IsCollided.Subscribe(collision =>
                   {
                       if (!collision.IsCollided) return;
                       if (playData.timeLevel - lastHit < DamageTimeout) return;

                       lastHit = playData.timeLevel;
                       hits.Add(BotHit.Capture(collision, playData, playerService, botService.Reflex));
                   }))
            {
                // WHAT THE RUN COSTS TO HOLD, sampled every tick for the same reason the fingerprint
                // is printed every run: the editor's own "Memory consumption went from X GB" line is
                // emitted whenever the asset pipeline felt like it, and a corpus session that ended
                // 22 GB above its baseline could not be attributed to a level, a phase or even to
                // whether it was native or managed. Four counters read per tick is free.
                var baseline = MemoryProbe.Take();
                var peak = baseline;

                // WHICH LEVEL, NOT WHETHER ANY LEVEL. `IsInitialized && IsStarted` used to be enough
                // because the menu had no level of its own - and it now has one: the background runs
                // a real level with a real avatar, so both flags are ALREADY true when this line is
                // reached, the wait returns instantly on the MENU's level, and the loop below then
                // runs while that level is torn down. It exits on the first tick, and the progress
                // read after it dereferences a Level that is already gone - a NullReferenceException
                // out of PlayerService.FrameDuration, which names neither the scope nor the reason.
                //
                // Comparing the INSTANCE is what makes the predicate say what it always meant. It
                // cannot race: a level that is not the outgoing one is by definition the incoming
                // one, whether or not this test ever observes the gap between them.
                var outgoing = gameData.Level;

                scopes.Load("Game");

                yield return WaitFor(
                    () => playerService.IsInitialized && playerService.IsStarted
                          && gameData.Level != null && !ReferenceEquals(gameData.Level, outgoing),
                    SetupSeconds, "this case's own level to start");

                var loaded = MemoryProbe.Take();

                // THE PROFILE THE RUN ACTUALLY PLAYED UNDER, ASSERTED RATHER THAN ASSUMED. The
                // reflex driver is built once and kept for the session, so before it re-resolved its
                // profile every tick a corpus case inherited whichever screen asked for a bot first
                // - and the menu's arena background asks on every boot. Every reflex number this
                // suite produced was then the MenuArena profile: a 24x14 grid with RingSlots forced
                // to 1, i.e. a bot with no lookahead, measured on a bar that assumes one. Nothing in
                // the report said so, because one slot fills instantly and the horizon read WARM on
                // 100% of ticks.
                if (bot.Kind == BotKind.Reflex && botService.Reflex is { HasLookahead: true })
                    Assert.AreEqual(ReflexBotDriver.ProfileFor(gameData.PlayerInfo),
                        botService.Reflex.Profile,
                        $"'{bot.Name}' must play the profile its launch resolves to");

                var budget = Mathf.CeilToInt(playerService.SecondsDuration / Step)
                             + OverrunFrameBudget;

                // The trace is written AFTER the frame has run, so the last entry is the tick the hit
                // landed on and everything above it is the approach - which is what actually explains
                // a failure. Reading these fields is free: the service kept them for the debug overlay
                // rather than recomputing anything.
                while (playerService.IsStarted && trace.Ticks < budget)
                {
                    yield return null;

                    // The tail is a 240-tick ring, so by the end of the level it holds the end of the
                    // level. What a failure needs is the run-up to the FIRST hit, captured here while
                    // it is still in the ring.
                    if (hits.Count > 0 && firstTail == null) firstTail = trace.FormatTail();

                    var reflex = botService.Reflex;
                    var lookahead = reflex is { HasLookahead: true } ? reflex.Lookahead : null;

                    // THE POSITION COMES FROM WHICHEVER BOT IS ACTUALLY PLAYING. It was the reflex
                    // driver's unconditionally, which on a warm case is a driver nothing ever asks -
                    // so distance travelled, the fingerprint and "standing still" all read zero on
                    // runs that had passed, and the warnings derived from them read wrong. The rest
                    // of the per-tick record IS the reflex lookahead's own vocabulary (clearance, the
                    // horizon, rasterizer work) and stays empty for a warm run by construction: that
                    // bot has no per-tick decision to describe, it has a route.
                    var avatarPosition = bot.Kind == BotKind.Warm
                        ? botService.Warm?.LastAvatarPosition ?? default
                        : reflex?.LastAvatarPosition ?? default;

                    trace.Record(playData.frameLevel, playData.timeLevel,
                        avatarPosition,
                        player.LevelFrameState.FramePlayerData.Value.Collision,
                        reflex?.LastDecision ?? default, reflex?.Horizon ?? 0,
                        reflex is { IsHorizonFull: true },
                        lookahead?.BuildMs ?? 0d, lookahead?.RasterizeMs ?? 0d,
                        lookahead?.DecideMs ?? 0d, lookahead?.ProbeMs ?? 0d,
                        lookahead?.ProbeCount ?? 0,
                        player.LevelFrameState.FrameInstances.CameraTransform.FullSize,
                        lookahead?.Resolution ?? int2.zero,
                        // Zero while the dash makes it untouchable, so the trace keeps the largest.
                        player.OverlapDetectionProvider.CircleData.Radius,
                        lookahead?.RasterCells ?? 0L,
                        lookahead?.RasterSolves ?? 0L,
                        lookahead?.RasterShapes ?? 0L,
                        lookahead?.RasterRetries ?? 0L,
                        lookahead?.RasterScheduled ?? 0L);

                    peak = MemoryProbe.Max(peak, MemoryProbe.Take());
                }

                var progress = playerService.GetLevelProgress();

                TestContext.WriteLine($"[corpus] '{level.Name}' reached {progress * 100f:0.0}%");
                TestContext.WriteLine(trace.FormatSummary(Step));
                TestContext.WriteLine(MemoryProbe.Report(level.Name, baseline, loaded, peak,
                    MemoryProbe.Take()));

                // Printed on a PASS as well, because a green case that never had collision live, or
                // that spent the run with a cold horizon, has not tested what it claims to.
                var warnings = trace.FormatWarnings();
                if (warnings != null) TestContext.WriteLine(warnings);

                if (hits.Count > 0)
                    Assert.Fail(Report(level, seed, bot, hits, firstTail, gameData, playerService,
                        botService.Reflex, botService.Warm, trace));

                Assert.Less(trace.Ticks, budget,
                    $"'{level.Name}' never finished - the run was cut off at its frame budget");
            }
        }

        /// <summary> Spins frames until a condition holds, failing rather than hanging. Bounded by
        /// REAL time, since what it waits for is work rather than playback. </summary>
        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds, string what)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (condition()) yield break;
                yield return null;
            }

            Assert.Fail($"timed out after {seconds:0} s waiting for {what}");
        }

        // WHAT THE FAILURE HAS TO SAY, so that a red case is actionable without replaying it by hand.
        //
        // THREE VERDICTS, NOT TWO, and the third is the one the first version got wrong. `Clearance`
        // is the CHOSEN CELL's, not the avatar's - so a bot standing inside a collider while heading
        // for somewhere roomy reported "thought it was safe", which sent the reader looking for a
        // rasterizer bug that was not there. `SecondsToImpact` is the avatar's OWN cell, and zero on
        // it means the bot knew perfectly well and its escape was simply too slow.

        private static string Report(in BotCorpusCase level, int seed, BotCorpusBot bot,
            List<BotHit> hits, string firstTail, GameData gameData, PlayerService playerService,
            ReflexBotDriver reflex, WarmBotDriver warm, BotRunTrace trace)
        {
            using var culture = BotReportCulture.Invariant();

            var lookahead = reflex is { HasLookahead: true } ? reflex.Lookahead : null;
            var hit = hits[0];
            var name = ObjectName(gameData, hit.ObjectId);

            var report = new StringBuilder();
            report.AppendLine($"{bot.Name} BOT WAS HIT {hits.Count} TIME(S) on corpus level " +
                              $"'{level.Name}'");
            report.AppendLine($"  hits      {hits.Count} over {trace.Ticks} ticks - THE NUMBER TO " +
                              "COMPARE BUILDS ON; the first-hit frame below is one sample of a " +
                              "chaotic run and moves under changes that are neutral");
            report.AppendLine("  the first hit is detailed below; every one of them:");
            for (var i = 0; i < hits.Count; i++)
                report.AppendLine($"    {i + 1,3}. frame {hits[i].Frame,6} " +
                                  $"({hits[i].Progress * 100f,5:0.0}%)  " +
                                  $"{ObjectName(gameData, hits[i].ObjectId)}");
            report.AppendLine();
            report.AppendLine($"FIRST HIT on '{level.Name}'");
            report.AppendLine($"  frame     {hit.Frame} / {playerService.FrameDuration} " +
                              $"({hit.TimeLevel:0.00} s of {playerService.SecondsDuration:0.00} s, " +
                              $"{hit.Progress * 100f:0.0}%), tick {trace.Ticks}");
            report.AppendLine($"  seed      {seed} (pinned)  step {Step:0.0000} s  lives {Lives}");
            report.AppendLine($"  avatar    {hit.AvatarPosition}  " +
                              $"walk {hit.WalkRadius:0.00}  dash {hit.DashRadius:0.00}");
            report.AppendLine($"  hit by    {name} at {hit.CollisionPoint}");
            report.AppendLine($"  bot       target {hit.Decision.Target}  " +
                              $"dir {hit.Decision.Direction}  " +
                              $"clearance {hit.Decision.Clearance:0.000} (of the cell it chose)");
            report.AppendLine($"            impact in {hit.Decision.SecondsToImpact:0.000} s " +
                              "(of the cell it stood in)  " +
                              $"dash {hit.Decision.DashPressed} ({hit.Decision.DashReason})");
            report.AppendLine($"  verdict   {Verdict(hit.Decision)}");

            if (lookahead != null)
                report.AppendLine($"  horizon   {hit.Horizon} slots, warm {hit.IsHorizonFull}, " +
                                  $"stride {hit.Stride}, builds {hit.Builds}  |  " +
                                  $"last tick build {lookahead.BuildMs:0.00} ms  " +
                                  $"raster {lookahead.RasterizeMs:0.00} ms  " +
                                  $"decide {lookahead.DecideMs:0.00} ms");

            // WHAT THE WARM BOT'S FAILURE ACTUALLY NEEDS, and the reflex columns above cannot
            // say any of it - they read as zeros on a warm run, which is honest but useless. The
            // pair that matters is PLAN hits against VERIFIED hits: the bake already replayed this
            // route against this narrowphase and said what it expected, so a run that was hit more
            // often than the bake predicted is a FOLLOWER problem (the route was fine and the avatar
            // did not fly it), while one hit exactly as often is a PLAN problem (the route was never
            // clean and the bake said so). Nothing else separates those two, and they have opposite
            // fixes.
            var route = warm == null ? null : warm.Route;
            if (route != null)
            {
                report.AppendLine();
                report.AppendLine($"WARM ROUTE for '{level.Name}'");
                report.AppendLine($"  outcome   {warm.Outcome}, {route.Count} waypoints, " +
                                  $"key {route.Key}");
                report.AppendLine($"  bake      {route.Report}");
                report.AppendLine($"  read as   plan {route.Report.PlanHits} / verified " +
                                  $"{route.Report.VerifiedHits} / actual {hits.Count} - " +
                                  "verified below actual means the FOLLOWER drifted off a route the " +
                                  "bake had already flown clean; verified at or above it means the " +
                                  "PLAN never had a clean line and knew it");

                if (route.TryGetPosition(hit.Frame, out var planned))
                    report.AppendLine($"  at impact route wanted {planned}, avatar was at " +
                                      $"{hit.AvatarPosition}");
            }
            else if (bot.Kind == BotKind.Warm)
            {
                report.AppendLine();
                report.AppendLine("WARM ROUTE: none - the bake produced nothing, so the bot declined " +
                                  "every frame and this run measured the PLAYER's own (absent) input");
            }

            report.AppendLine($"  repro     Menu -> '{level.Name}' -> Bot {bot.Name} " +
                              $"({bot.Kind} from {bot.Launch}), seed {seed}, " +
                              $"speed 1.0; watch around frame {hit.Frame}");

            report.AppendLine();
            report.AppendLine(trace.FormatSummary(Step));

            // The run up to the hit, not just the hit. Every failure this bot has produced was a
            // decision taken a beat earlier - a cold horizon, a target chosen across a band that had
            // not closed yet, a dash spent on reach that was owed to time - and the landing frame is
            // silent about which of those it was.
            report.AppendLine();
            report.AppendLine($"  the last {BotRunTrace.Tail} ticks before the FIRST hit:");
            report.Append(firstTail ?? trace.FormatTail());
            return report.ToString();
        }

        /// <summary> Which of the three failures this is, and therefore where to look. </summary>
        private static string Verdict(in ReflexDecision decision)
        {
            if (!decision.Valid)
                return "NO DECISION - the job returned nothing; the field or the reach filter is at fault";

            if (decision.SecondsToImpact <= 0f)
                return "IT KNEW - its own cell was already lethal, and the escape was too slow. " +
                       "A steering or dash-urgency question, not a perception one";

            if (decision.Clearance <= 0f)
                return "NOWHERE TO GO - even the best reachable cell was lethal. " +
                       "A horizon, reach or level-difficulty question";

            return "THOUGHT IT WAS SAFE - it was heading somewhere the field called roomy and was hit " +
                   "anyway. A clearance-field question: the rasterizer, the metric, the collapse";
        }

        private static string ObjectName(GameData gameData, ObjectId objectId)
        {
            if (!gameData.ValidLevel) return $"object {objectId}";
            return gameData.Level.Game.Objects.TryGetValue(objectId, out var obj)
                ? $"object {objectId} '{obj.Name}' span {obj.Span}"
                : $"object {objectId} (no longer in the level)";
        }

        // Captured INSIDE the collision callback, never after the loop: by the time an assertion runs
        // the bot has moved on several frames and the state that explains the hit is gone.

        /// <summary> Everything about the moment the bot was touched. </summary>
        private readonly struct BotHit
        {
            public readonly ObjectId ObjectId;
            public readonly float2 CollisionPoint;
            public readonly float2 AvatarPosition;
            public readonly int Frame;
            public readonly float TimeLevel;
            public readonly float Progress;
            public readonly float WalkRadius;
            public readonly float DashRadius;
            public readonly int Horizon;
            public readonly bool IsHorizonFull;

            // READ OFF THE RING AT REPORT TIME THESE TWO LIED, AND LIED IN THE ONE DIRECTION THAT
            // LOOKS LIKE A BUG IN THE BOT. The report is built after the loop, by which point the
            // level has ended and BotService has invalidated the ring - so an ordinary run printed
            // "stride 0, builds 0", which is the signature of the FROZEN mode and reads as "the
            // lookahead never ran at all". It ran: the trace summary on the same report said the
            // horizon was warm on 99.7% of ticks.
            public readonly int Stride;
            public readonly int Builds;
            public readonly ReflexDecision Decision;

            private BotHit(ObjectId objectId, float2 collisionPoint, float2 avatarPosition, int frame,
                float timeLevel, float progress, float walkRadius, float dashRadius, int horizon,
                bool isHorizonFull, int stride, int builds, in ReflexDecision decision)
            {
                ObjectId = objectId;
                CollisionPoint = collisionPoint;
                AvatarPosition = avatarPosition;
                Frame = frame;
                TimeLevel = timeLevel;
                Progress = progress;
                WalkRadius = walkRadius;
                DashRadius = dashRadius;
                Horizon = horizon;
                IsHorizonFull = isHorizonFull;
                Stride = stride;
                Builds = builds;
                Decision = decision;
            }

            public static BotHit Capture(in CollisionResult collision, PlayData playData,
                PlayerService playerService, ReflexBotDriver reflex)
                => new(collision.ObjectId, collision.CollisionPoint,
                    reflex?.LastAvatarPosition ?? default,
                    playData.frameLevel, playData.timeLevel, playerService.GetLevelProgress(),
                    reflex?.LastWalkRadius ?? 0f, reflex?.LastDashRadius ?? 0f, reflex?.Horizon ?? 0,
                    reflex is { IsHorizonFull: true }, reflex?.Lookahead?.Stride ?? 0,
                    reflex?.Lookahead?.LastBuilds ?? 0, reflex?.LastDecision ?? default);
        }
    }
}
