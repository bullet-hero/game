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
    // Does the bot get through this level without being touched? A corpus suite over the REAL composition,
    // deterministic via Time.captureDeltaTime and a pinned seed, category 5_extreme (out of the cheap run).
    // Docs/Bots/README.md section 5

    /// <summary>
    /// Levels the bot must clear untouched, one test per folder in <see cref="BotCorpus"/>.
    /// </summary>
    public class BotCorpusTests
    {
        /// <summary> Fixed simulation step. 60 is what the tuning was done against, and what
        /// ReflexBotSettings' one-build-per-tick sizing assumes. </summary>
        private const float Step = 1f / 60f;


        // More lives than the level can spend: stopping at the first hit gives one chaotic number, while
        // counting every hit averages over the level. Docs/Bots/README.md section 5

        /// <summary> Lives the run is given - enough that the level ends the run, never a death. </summary>
        private const int Lives = 999;

        // Restated on purpose: a corpus run is only comparable with runs made under the same rule, so a
        // retuned AvatarRules.DamageTimeout must fail this and force a re-baseline.

        /// <summary> Seconds between distinct damaging events, mirroring
        /// <see cref="BH.SDK.Rules.AvatarRules.DamageTimeout"/> at the value the corpus was baselined
        /// against. </summary>
        private const float DamageTimeout = 1f;

        // In real seconds, not frames: with captureDeltaTime a frame costs whatever the machine takes.

        /// <summary> How long to wait for a scope or a level to come up. </summary>
        // A ceiling on a hang, generous because the warm bot bakes inside it; the per-case [Timeout] binds.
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

        // Unloaded in TearDown on every path (a field, not the test body: Assert.Fail skips the body). A
        // screen live at scene destruction tears down in the wrong order and throws in the NEXT case.
        private ScopeManager _scopes;

        // LevelPlayerInfo.Seed pins what the engine draws, not UnityEngine.Random, which the avatar still
        // uses (blink timer, degenerate knockback); unpinned, a run is unreproducible. Docs/Bots/README.md

        [SetUp]
        public void RememberTiming()
        {
            _scopes = null;
            _randomState = Random.state;
            Random.InitState(RandomSeed);

            _captureDeltaTime = Time.captureDeltaTime;
            _targetFrameRate = Application.targetFrameRate;
            _timeScale = Time.timeScale;

            // Or the cost numbers measure the window manager: an unfocused Editor (the ParrelSync clone) is
            // throttled, which inflates per-tick maxima. Restored in TearDown. Docs/Bots/README.md section 5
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

        // NUnit's default of 180 s is shorter than a legitimate corpus case; the run's own frame budget
        // catches a real hang.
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

            // The scope exists before its container does: RootScope.Awake waits for its panel tree, so
            // LifetimeScope.Find can return a scope with a null Container. Wait on the container, not on
            // RootEnabled (set by RootEntryPoint, which is resolved out of that container).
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

            // Before the level is loaded: playback starts the instant InitLevel returns, so any frame before
            // this advances the level by a real delta, and how many depends on parse time.
            Time.captureDeltaTime = Step;

            var meta = default(LevelMetaInfo);
            yield return loader.LoadMetaInfo(LevelLocation.OfDirectory(staged))
                .ToCoroutine(loaded => meta = loaded);
            Assert.IsNotNull(meta.Meta, $"'{level.Name}' has no readable metadata");
            gameData.SetMeta(meta);

            // The launch comes from the axis: ReflexBotDriver.ProfileFor reads the profile off it.
            gameData.SetPlayerInfo(new LevelPlayerInfo(false, bot.Kind, Lives, 1f, seed,
                bot.Launch));

            // Takes out what only exists to be looked at or heard. An AudioSource's clock does not follow
            // captureDeltaTime, so a playing track would be re-seeked every frame.
            player.AudioMuted = true;
            player.EffectsActive = false;
            player.PostProcessingActive = false;

            var hits = new List<BotHit>();
            var trace = new BotRunTrace();
            string firstTail = null;

            // Debounced as the game debounces it: IsCollided fires every overlapping frame, so a raw count
            // would measure time inside colliders (AvatarRules.DamageTimeout is the game's answer).
            var lastHit = float.NegativeInfinity;

            using (player.OverlapDetectionProvider.IsCollided.Subscribe(collision =>
                   {
                       if (!collision.IsCollided) return;
                       if (playData.timeLevel - lastHit < DamageTimeout) return;

                       lastHit = playData.timeLevel;
                       hits.Add(BotHit.Capture(collision, playData, playerService, botService.Reflex));
                   }))
            {
                // Sampled every tick: the editor's own memory line fires whenever the asset pipeline likes
                // and cannot attribute a rise to a level, a phase or native versus managed.
                var baseline = MemoryProbe.Take();
                var peak = baseline;

                // Which level, not whether any: the menu runs its own level, so both flags are already true
                // here. Comparing the INSTANCE against the outgoing one is what cannot race.
                var outgoing = gameData.Level;

                scopes.Load("Game");

                yield return WaitFor(
                    () => playerService.IsInitialized && playerService.IsStarted
                          && gameData.Level != null && !ReferenceEquals(gameData.Level, outgoing),
                    SetupSeconds, "this case's own level to start");

                var loaded = MemoryProbe.Take();

                // The profile the run played under, asserted not assumed: the menu arena asks for a bot first
                // on every boot (Docs/Bots/README.md section 5).
                if (bot.Kind == BotKind.Reflex && botService.Reflex is { HasLookahead: true })
                    Assert.AreEqual(ReflexBotDriver.ProfileFor(gameData.PlayerInfo),
                        botService.Reflex.Profile,
                        $"'{bot.Name}' must play the profile its launch resolves to");

                var budget = Mathf.CeilToInt(playerService.SecondsDuration / Step)
                             + OverrunFrameBudget;

                // The trace is written after the frame ran, so the last entry is the tick the hit landed on.
                while (playerService.IsStarted && trace.Ticks < budget)
                {
                    yield return null;

                    // The tail is a 240-tick ring, so by the end of the level it holds the end of the
                    // level. What a failure needs is the run-up to the FIRST hit, captured here while
                    // it is still in the ring.
                    if (hits.Count > 0 && firstTail == null) firstTail = trace.FormatTail();

                    var reflex = botService.Reflex;
                    var lookahead = reflex is { HasLookahead: true } ? reflex.Lookahead : null;

                    // The position comes from whichever bot plays (a warm run's reflex driver is never
                    // asked); the rest of the record is reflex vocabulary and stays empty for a warm run.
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

        // Three verdicts, not two: Clearance is the CHOSEN cell's, SecondsToImpact the avatar's OWN cell, and
        // zero on it means the bot knew and its escape was too slow.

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

            // Plan hits against verified hits separate a FOLLOWER problem from a PLAN problem (the reflex
            // columns read zero on a warm run). Docs/Bots/README.md section 5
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

            // The run up to the hit, not just the hit: every failure was a decision taken a beat earlier.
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

            // Captured in the loop: by report time BotService has invalidated the ring, so a read there
            // prints "stride 0, builds 0", the signature of the FROZEN mode.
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
