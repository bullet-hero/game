using System;
using System.Threading;
using BH.GamePlayer;
using BH.GamePlayer.Bots.Warm;
using BH.GamePlayer.Bots.Warm.Models;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Unity.Mathematics;

namespace BH.Services.Root.Services.Bots
{
    // WARM BOT v1 - the host half of it. It owns the bake, drives it a slice of a frame at a time
    // while the loading screen is up, and afterwards turns the route that came back into one
    // AvatarInput per frame.
    //
    // WHY IT IS A DIFFERENT BOT RATHER THAN A SETTING ON THE REFLEX ONE. Reflex knows nothing about
    // the level until it plays it: it looks a fraction of a second ahead, every frame, and pays for
    // that lookahead for as long as it runs - which is why it can be cornered by a pattern that had
    // to be entered correctly a second earlier. This one inverts both halves. It works the route out
    // ONCE, before the run, against the whole level rather than a horizon, and then plays it back -
    // so what it costs is a bake rather than a frame budget, and what it can do is commit to a plan
    // no amount of lookahead would have found.
    //
    // IT DRIVES IN TARGET MODE, WHICH IS THE OPPOSITE OF WHAT THE REFLEX DRIVER DOES, and for the
    // opposite reason. Reflex has a heading and no destination - it knows which way is roomier, not
    // where it is going - so a direction is the honest shape for it. This one has a destination and
    // no opinion at all about heading, and handing the avatar a target lets its own chase, its step
    // clamp and its arrival snap absorb the difference between the frame rate the route was verified
    // at and the one the player is running. Nothing announces a cursor either way: a bot is
    // substituted in ABOVE ControlService, so HasCursor stays false for a player who is not there.
    //
    // A ROUTE OUTLIVES A RESTART, AND NO OTHER BOT'S STATE DOES. See WarmBakeKey: what invalidates a
    // lookahead is the playhead moving, and what invalidates a route is the LEVEL changing. So
    // Invalidate here drops the playback bookkeeping and leaves the route standing, and the key is
    // re-checked every frame against the live level rather than trusted.

    /// <summary> Bakes a route before the run and follows it. </summary>
    public sealed class WarmBotDriver : IBotDriver, IBotPrebake
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly WarmBotSettings _settings;
        private readonly AvatarSettings _avatarSettings;

        private WarmRoute _route;
        private WarmBake _bake;

        // Which waypoint the last dash was pressed at. A route says a dash is spent across a whole
        // SLOT, which is several frames; a press is an edge. This is what turns one into the other,
        // and it is per-playback rather than per-route, so a restart may spend the same dash again.
        private int _dashedIndex = -1;

        // The level frame the debounce above was last answered for. A rewind is the only thing that
        // makes it move backwards, and it is the only thing that can tell one - see ConsumeDash.
        private int _lastFrame = int.MinValue;

        public WarmBotDriver(GameData gameData, PlayData playData, PlayerService playerService,
            LevelPlayer player, LevelPlayerSettings playerSettings, WarmBotSettings settings,
            AvatarSettings avatarSettings)
        {
            _gameData = gameData;
            _playData = playData;
            _playerService = playerService;
            _player = player;
            _playerSettings = playerSettings;
            _settings = settings;
            _avatarSettings = avatarSettings;
        }

        /// <summary> How the last bake ended. </summary>
        public BotPrebakeOutcome Outcome { get; private set; } = BotPrebakeOutcome.None;

        /// <summary> The route being followed, or null. </summary>
        public WarmRoute Route => _route;

        /// <summary> What the last bake did and what it is willing to claim. </summary>
        public WarmBakeReport Report => _route?.Report ?? default;

        // KEPT SO THE CORPUS CAN MEASURE THIS BOT AT ALL. BotRunTrace records one avatar position per
        // tick - distance travelled, the fingerprint that makes two runs comparable, how much of the
        // run was spent standing still - and it took that position off ReflexBotDriver, which on a
        // warm run is never asked anything. Every one of those numbers came out zero, and the
        // warnings derived from them came out wrong ("the horizon was cold"), on runs that had passed.
        //
        // It is where the avatar WAS when it was asked, not where the route said to be: the whole
        // value of the pair is the difference between them.

        /// <summary> Where the avatar stood the last time this driver was asked for input. </summary>
        public float2 LastAvatarPosition { get; private set; }

        /// <summary> Where the route wanted it to be at that moment. </summary>
        public float2 LastRouteTarget { get; private set; }

        // THE ROUTE IS NOT DROPPED HERE, and that is the one place this driver disagrees with every
        // other consumer of Invalidate. BotService raises it on a load, a start, a stop, an edit and a
        // reseed, because for a lookahead all five mean "the frame you planned for is not the frame
        // that will play". For a route only some of them mean anything, and the ones that do change
        // the level's own identity - which the key catches, every frame, without this having to guess
        // which event just arrived.

        /// <summary> Drops the per-playback bookkeeping. The route survives - see the header. </summary>
        public void Invalidate()
        {
            _dashedIndex = -1;
            _lastFrame = int.MinValue;
        }

        #region Bake

        // THE ONLY PLACE A BAKE HAPPENS, and it is reached from Services.Game's GameEntryPoint alone -
        // between the level being built and the game screen being shown. That is what makes "the warm
        // bot bakes in normal play only" structural rather than a flag: the editor's own preview
        // avatar never goes through that entry point, so it never gets here, so it declines.

        public async UniTask PrepareAsync(IBotPrebakeHost host, CancellationToken token)
        {
            _route = null;
            _dashedIndex = -1;
            _lastFrame = int.MinValue;
            Outcome = BotPrebakeOutcome.None;

            if (!_playerService.IsInitialized || !_gameData.LevelState.Initialized)
            {
                Outcome = BotPrebakeOutcome.Failed;
                return;
            }

            var runtime = _settings.ToRuntime();
            _bake = new WarmBake(_playerSettings, runtime, BuildContext(), _player.Capacities);

            try
            {
                while (_bake.Step(ref _gameData.LevelState, host.FrameBudgetMs))
                {
                    host.ReportProgress(_bake.Progress);
                    await host.YieldFrame(token);
                }

                _route = _bake.Result;
                Outcome = _route == null ? BotPrebakeOutcome.Failed : BotPrebakeOutcome.Ready;

                if (_route != null) LogReport(runtime);
            }
            catch (OperationCanceledException)
            {
                // THE PLAYER ABANDONED THE WAIT, WHICH IS AN ANSWER RATHER THAN AN ERROR. Dropping the
                // partial route is the whole of the handling: with none, TryGetInput declines, and
                // declining is exactly "the player keeps their own controls" - the same path a bot
                // that is chosen but not implemented already takes.
                _route = null;
                Outcome = BotPrebakeOutcome.Cancelled;
            }
            finally
            {
                _bake?.Dispose();
                _bake = null;
                host.ReportProgress(1f);
            }
        }

        private void LogReport(in WarmRuntimeSettings runtime)
        {
            if (!runtime.Diagnostics || _route == null) return;

            // One line, and it names the pair that separates the two failure modes: a plan that
            // expected no hits and a replay that found some means the grid is too coarse for this
            // level, while both being non-zero means the level has no clean line through it.
            //
            // THE KEY CARRIES THE SEED, and printing it is the whole answer to "was this baked for
            // the run it is being played on". It cannot be anything else by construction - the bake
            // reads the LIVE LevelState and BuildInstancesJob keys every random draw off that same
            // Settings.Seed - and TryGetInput re-checks the key every frame, so a mismatch would make
            // the bot decline outright rather than play a route from another roll. The line is what
            // lets that be verified rather than argued.
            //
            // The grid shape rides along because it is not in the report and every other number in
            // the line is read against it: a verified hit count means one thing at 128x72 with three
            // samples a slot and quite another at 64x36 with one.
            BHLogger.Log<WarmBotDriver>(
                $"route {_route.Count} waypoints for {_route.Key} " +
                $"| grid {runtime.Resolution.x}x{runtime.Resolution.y} " +
                $"x{runtime.SweepSubSamples} samples | {_route.Report}");
        }

        // WHAT THE BAKE NEEDS THAT IS NOT A CONSTANT, and there is not much of it left. Every number
        // about the avatar - its speeds, its dash and knockback windows, its scale, its hitbox, and
        // now the damage timeout - is an AvatarRules constant the bake reads for itself, so what
        // still has to be handed over is only what this RUN is: its clock, its length, its seed and
        // where the avatar starts.

        private WarmBakeContext BuildContext()
            => new(_playerService.Framerate, _playerService.FrameDuration,
                _gameData.LevelState.Settings.Seed, _avatarSettings.DefaultRunData.avatarPosition);

        #endregion

        #region Playback

        // FALSE ONLY WHEN THERE IS NO ROUTE AT ALL, which is the same discipline ReflexBotDriver's
        // header states from the other side. A bot that is driving must not hand the avatar back on
        // the frames it has nothing to say about - that reads as the player's controls flickering in
        // and out - so a frame with no instruction is AvatarInput.None with `true`, a deliberate
        // stand-still. The three cases that answer `false` are all "this bot is not driving": the
        // bake was cancelled, the bake failed, or the route belongs to a different level.

        public bool TryGetInput(AvatarController controller, out AvatarInput input)
        {
            input = AvatarInput.None;

            if (_route == null || _route.IsEmpty) return false;

            // Re-checked every frame rather than on an event: a stale route is worse than no route,
            // because it plays confidently into a hazard, and no arrangement of subscriptions is as
            // reliable as asking the level what it is.
            if (!_route.Key.Equals(LiveKey()))
            {
                _route = null;
                return false;
            }

            if (!_playerService.IsInitialized || !_gameData.LevelState.Initialized) return true;

            LastAvatarPosition = controller.RunData.avatarPosition;

            var frame = _playData.frameLevel;
            if (!_route.TryGetPosition(frame, out var position)) return true;

            LastRouteTarget = position;
            input = AvatarInput.FromTarget(position, ConsumeDash(controller, frame));
            return true;
        }

        /// <summary> Whether the dash is pressed on this frame - true once per slot the route dashes
        /// across, however many times this frame is asked about. </summary>
        private bool ConsumeDash(AvatarController controller, int frame)
        {
            // A REWIND IS NOT A FRAME ALREADY ANSWERED, and nothing above this line can tell the two
            // apart. CheckpointService rewinds a run that is still going through PlayerService
            // .SeekFrame, which deliberately fires nothing - the route is still this level's, so
            // Invalidate would be wrong - and the debounce is therefore the one piece of per-playback
            // state that survives the jump. Left standing it swallows exactly the press that matters:
            // the checkpoint lands before the waypoint the last dash was spent on, IndexOfFrame
            // answers that same index on the way back through, the press is refused as a repeat, and
            // the route walks into the hazard the dash existed to cross - on every retry, identically,
            // which is what a player reads as the bot having given up. A backward playhead clears it.
            if (frame < _lastFrame) _dashedIndex = -1;
            _lastFrame = frame;

            if (!_route.IsDashing(frame)) return false;

            var index = _route.IndexOfFrame(frame);
            if (index == _dashedIndex) return false;

            // A PRESS IS ONLY SPENT WHEN THE AVATAR CAN ACTUALLY TAKE IT. AvatarController.Dash
            // SWALLOWS a press that fails CanDash and says nothing about it, so marking the index
            // answered before asking threw the dash away for good: the slot is then "already
            // dashed", every later frame of it is refused as a repeat, and the route walks into the
            // thing the dash existed to cross.
            //
            // It is not a rare race. The bake's own verifier presses on the first frame of the slot
            // where `!InDash && CanDash`, i.e. it WAITS for the window; the driver asked once, on
            // the first frame of the slot, which is exactly where a cooldown started by the previous
            // dash is most likely to still be running. AvatarMovement.CanDash is two questions, not
            // one - AvatarRules.DashCooldown from the last launch AND a frame observed while
            // touchable - so the driver could also lose the press to a window that had not opened
            // yet even with the cooldown spent. AvatarController.CanDash adds a third, the arrival
            // ramp, which is what the first slot of every run and of every respawn sits inside.
            //
            // Measured signature on the corpus: quaternions baked 3 dashes, verified 2 hits and took
            // 3 - the route was flown without a dash the plan had counted on. Asking first makes the
            // driver retry on the next frame of the same slot, which is what the verifier does.
            if (!controller.CanDash) return false;

            _dashedIndex = index;
            return true;
        }

        private WarmBakeKey LiveKey()
            => new(_gameData.LevelState.Settings.Seed, _playerService.Framerate,
                _playerService.FrameDuration);

        #endregion

        public void Dispose()
        {
            _bake?.Dispose();
            _bake = null;
            _route = null;
        }
    }
}