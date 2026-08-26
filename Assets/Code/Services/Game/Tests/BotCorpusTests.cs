using System.Collections;
using System.Collections.Generic;
using System.Text;
using BH.Core.Models;
using BH.Core.Services;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Bot;
using BH.SDK.Models.Primitives;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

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
    // the bot's own horizon SHRINKS when frames get long (BotSettings.MaxBuildsPerTick), so a suite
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
        /// BotSettings' one-build-per-tick sizing assumes. </summary>
        private const float Step = 1f / 60f;

        /// <summary> Pinned through LevelPlayerInfo, the highest tier of seed resolution - so a level
        /// with randomised content plays the same run every time. Any non-zero value will do; this one
        /// is only memorable. </summary>
        private const int Seed = 1234;

        /// <summary> Lives the run is given. Three, like an ordinary launch: the bot is supposed to
        /// play by the player's rules, and a test that made it immortal would be testing a different
        /// thing from the one it asserts. </summary>
        private const int Lives = 3;

        // IN REAL SECONDS, NOT IN FRAMES, and that distinction is the whole of it. Everything waited
        // for here is asynchronous WORK - a panel being built, sixteen megabytes of level being parsed -
        // and once Time.captureDeltaTime is set a frame costs whatever the machine takes rather than
        // a sixtieth of a second. A frame budget therefore measures nothing: volcano burned 1200 of
        // them in six seconds and was declared hung while it was still reading its own file.

        /// <summary> How long to wait for a scope or a level to come up. </summary>
        private const float SetupSeconds = 180f;

        /// <summary> Slack on top of the level's own length before the run is called hung. </summary>
        private const int OverrunFrameBudget = 600;

        private float _captureDeltaTime;
        private int _targetFrameRate;
        private float _timeScale;

        private BotCorpusCase _staged;
        private bool _hasStaged;

        [SetUp]
        public void RememberTiming()
        {
            _captureDeltaTime = Time.captureDeltaTime;
            _targetFrameRate = Application.targetFrameRate;
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void RestoreTiming()
        {
            Time.captureDeltaTime = _captureDeltaTime;
            Application.targetFrameRate = _targetFrameRate;
            Time.timeScale = _timeScale;

            if (!_hasStaged) return;
            BotCorpus.Unstage(_staged);
            _hasStaged = false;
        }

        [UnityTest]
        [TestCaseSource(typeof(BotCorpus), nameof(BotCorpus.Cases))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public IEnumerator Corpus_Level_IsClearedWithoutDamage(BotCorpusCase level)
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

            var container = root.Container;
            var gameData = container.Resolve<GameData>();
            var playData = container.Resolve<PlayData>();
            var playerService = container.Resolve<PlayerService>();
            var botService = container.Resolve<BotService>();
            var player = container.Resolve<LevelPlayer>();
            var loader = container.Resolve<LevelLoaderService>();
            var scopes = container.Resolve<ScopeManager>();

            yield return WaitFor(() => gameData.RootEnabled, SetupSeconds, "the root to boot");
            Application.targetFrameRate = -1;

            var meta = default(LevelMetaInfo);
            yield return loader.LoadMetaInfo(staged).ToCoroutine(loaded => meta = loaded);
            Assert.IsNotNull(meta.Meta, $"'{level.Name}' has no readable metadata");
            gameData.SetMeta(meta);

            gameData.SetPlayerInfo(new LevelPlayerInfo(false, true, Lives, 1f, Seed,
                LaunchSource.Menu));

            // Nothing here changes what collides - it takes the parts of a frame that only exist to
            // be looked at and listened to out of the loop. The audio one is not just speed: an
            // AudioSource's own clock does not follow captureDeltaTime, so a playing track would
            // diverge from the level and be re-seeked every single frame.
            player.AudioMuted = true;
            player.EffectsActive = false;
            player.PostProcessingActive = false;

            var hits = new List<BotHit>();
            var trace = new BotRunTrace();

            using (player.OverlapDetectionProvider.IsCollided.Subscribe(collision =>
                   {
                       if (!collision.IsCollided) return;
                       hits.Add(BotHit.Capture(collision, playData, playerService, botService));
                   }))
            {
                scopes.Load("Game");

                yield return WaitFor(() => playerService.IsInitialized && playerService.IsStarted,
                    SetupSeconds, "the level to start");

                // Only now: from here the level plays at the machine's speed rather than at the wall
                // clock's, and every frame carries exactly Step seconds however long it really took.
                // Setting it any earlier would put the loading itself into that regime for nothing.
                Time.captureDeltaTime = Step;

                var budget = Mathf.CeilToInt(playerService.SecondsDuration / Step)
                             + OverrunFrameBudget;

                // The trace is written AFTER the frame has run, so the last entry is the tick the hit
                // landed on and everything above it is the approach - which is what actually explains
                // a failure. Reading these fields is free: the service kept them for the debug overlay
                // rather than recomputing anything.
                while (playerService.IsStarted && hits.Count == 0 && trace.Ticks < budget)
                {
                    yield return null;

                    var lookahead = botService.HasLookahead ? botService.Lookahead : null;
                    trace.Record(playData.frameLevel, playData.timeLevel,
                        botService.LastAvatarPosition,
                        player.LevelFrameState.FramePlayerData.Value.Collision,
                        botService.LastDecision, botService.Horizon, botService.IsWarm,
                        lookahead?.BuildMs ?? 0d, lookahead?.RasterizeMs ?? 0d,
                        lookahead?.DecideMs ?? 0d,
                        player.LevelFrameState.FrameInstances.CameraTransform.FullSize,
                        lookahead?.Resolution ?? int2.zero,
                        // Zero while the dash makes it untouchable, so the trace keeps the largest.
                        player.OverlapDetectionProvider.CircleData.Radius);
                }

                var progress = playerService.GetLevelProgress();

                TestContext.WriteLine($"[corpus] '{level.Name}' reached {progress * 100f:0.0}%");
                TestContext.WriteLine(trace.FormatSummary(Step));

                // Printed on a PASS as well, because a green case that never had collision live, or
                // that spent the run with a cold horizon, has not tested what it claims to.
                var warnings = trace.FormatWarnings();
                if (warnings != null) TestContext.WriteLine(warnings);

                if (hits.Count > 0)
                    Assert.Fail(Report(level, hits[0], gameData, playerService, botService, trace));

                Assert.Less(trace.Ticks, budget,
                    $"'{level.Name}' never finished - the run was cut off at its frame budget");
            }

            scopes.Load("Menu");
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

        private static string Report(in BotCorpusCase level, in BotHit hit, GameData gameData,
            PlayerService playerService, BotService botService, BotRunTrace trace)
        {
            var lookahead = botService.HasLookahead ? botService.Lookahead : null;
            var name = ObjectName(gameData, hit.ObjectId);

            var report = new StringBuilder();
            report.AppendLine($"BOT WAS HIT on corpus level '{level.Name}'");
            report.AppendLine($"  frame     {hit.Frame} / {playerService.FrameDuration} " +
                              $"({hit.TimeLevel:0.00} s of {playerService.SecondsDuration:0.00} s, " +
                              $"{hit.Progress * 100f:0.0}%), tick {trace.Ticks}");
            report.AppendLine($"  seed      {Seed} (pinned)  step {Step:0.0000} s  lives {Lives}");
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
                report.AppendLine($"  horizon   {hit.Horizon} slots, warm {hit.IsWarm}, " +
                                  $"stride {lookahead.Stride}, builds {lookahead.LastBuilds}  |  " +
                                  $"build {lookahead.BuildMs:0.00} ms  " +
                                  $"raster {lookahead.RasterizeMs:0.00} ms  " +
                                  $"decide {lookahead.DecideMs:0.00} ms");

            report.AppendLine($"  repro     Menu -> '{level.Name}' -> Auto ON, seed {Seed}, " +
                              $"speed 1.0; watch around frame {hit.Frame}");

            report.AppendLine();
            report.AppendLine(trace.FormatSummary(Step));

            // The run up to the hit, not just the hit. Every failure this bot has produced was a
            // decision taken a beat earlier - a cold horizon, a target chosen across a band that had
            // not closed yet, a dash spent on reach that was owed to time - and the landing frame is
            // silent about which of those it was.
            report.AppendLine();
            report.AppendLine($"  the last {BotRunTrace.Tail} ticks before it:");
            report.Append(trace.FormatTail());
            return report.ToString();
        }

        /// <summary> Which of the three failures this is, and therefore where to look. </summary>
        private static string Verdict(in BotDecision decision)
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
            public readonly bool IsWarm;
            public readonly BotDecision Decision;

            private BotHit(ObjectId objectId, float2 collisionPoint, float2 avatarPosition, int frame,
                float timeLevel, float progress, float walkRadius, float dashRadius, int horizon,
                bool isWarm, in BotDecision decision)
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
                IsWarm = isWarm;
                Decision = decision;
            }

            public static BotHit Capture(in CollisionResult collision, PlayData playData,
                PlayerService playerService, BotService botService)
                => new(collision.ObjectId, collision.CollisionPoint, botService.LastAvatarPosition,
                    playData.frameLevel, playData.timeLevel, playerService.GetLevelProgress(),
                    botService.LastWalkRadius, botService.LastDashRadius, botService.Horizon,
                    botService.IsWarm, botService.LastDecision);
        }
    }
}
