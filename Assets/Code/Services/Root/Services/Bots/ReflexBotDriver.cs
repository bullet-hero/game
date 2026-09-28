using BH.GamePlayer;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Avatars;
using BH.SDK.Rules;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;
using Unity.Mathematics;

namespace BH.Services.Root.Services.Bots
{
    // REFLEX BOT v1 - the host half of it. It owns the lookahead, feeds it this tick's context, and
    // turns the decision that comes back into the same AvatarInput any device would have produced.
    //
    // It lives HERE rather than in Services.Shared for one mechanical reason: the ring's validity is
    // decided by PlayData (speedModifier, frameLevel) and by PlayerService's lifecycle, both of which
    // are this assembly's. Services.Shared sits below Root and can see neither. BaseAvatarService -
    // the one place an input source is substituted - is this assembly's too, and both screen scopes
    // already reference it, so nothing about this needed an asmdef to change.
    //
    // What it deliberately does NOT do:
    // - Decide whether it is on, or which bot the player picked. That is the screen's question
    //   (LevelPlayerInfo.Bot in game, UserSettings in the editor), and BotService is what is told.
    // - Cache per frame, or subscribe to anything. BotService owns both, so this is ticked exactly
    //   once per frame and may keep state - the heading below - that assumes it.
    //
    // IT ALWAYS ANSWERS TRUE once it is asked. A tick it cannot decide is a deliberate stand-still
    // (AvatarInput.None), not a hand-back: the bot is playing, it simply has no instruction this
    // frame. Handing control to a player who is not there is what `false` means, and only a driver
    // that is not driving at all may say it.

    /// <summary>
    /// Drives the reflex bot's lookahead and hands out one <see cref="AvatarInput"/> per frame.
    /// </summary>
    public sealed class ReflexBotDriver : IBotDriver
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly ReflexBotSettings _settings;
        private readonly AvatarSettings _avatarSettings;

        private ReflexLookahead _lookahead;
        private ReflexRuntimeSettings _runtime;
        private ReflexProfile _profile;
        private int _levelVersion;

        // The heading, kept ACROSS frames and always unit length. The clearance field can change
        // between one frame and the next, and a bot that answers a step change with a step change
        // reads as a twitch rather than as a decision - so this is what the response time smooths.
        //
        // The THROTTLE is deliberately not kept: it is the decision's own, every tick. See
        // ReflexMath.SmoothHeading for what keeping them together cost.
        private float2 _heading;

        /// <summary> The last vector actually emitted - heading times throttle. Diagnostics. </summary>
        private float2 _move;

        private float _diagnosticsClock;
        private int _diagnosticsTicks;
        private int _diagnosticsDashes;
        private double _diagnosticsWorstMs;

        public ReflexBotDriver(GameData gameData, PlayData playData, PlayerService playerService,
            LevelPlayer player, LevelPlayerSettings playerSettings, ReflexBotSettings settings,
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

        /// <summary> Whether the lookahead exists at all. False until the bot is first switched on -
        /// a session that never autoplays allocates nothing. </summary>
        public bool HasLookahead => _lookahead != null;

        /// <summary> Which profile the live lookahead was built for. Meaningless while
        /// <see cref="HasLookahead"/> is false. </summary>
        public ReflexProfile Profile => _profile;

        /// <summary> The window's own state, for the editor's debug overlay. Null until first use. </summary>
        public ReflexLookahead Lookahead => _lookahead;

        /// <summary> Is the horizon behind the last decision full? </summary>
        public bool IsHorizonFull => _lookahead is { IsHorizonFull: true };

        /// <summary> How many slots the last decision actually saw. </summary>
        public int Horizon => _lookahead?.ValidSlots ?? 0;

        public ReflexDecision LastDecision { get; private set; }

        // What the last decision was made AGAINST, kept so a debug view can draw it rather than
        // recompute it. Two copies of the reach formula is exactly how such a view starts lying
        // about the thing it exists to show.

        /// <summary> Where the avatar stood when the last decision was made. </summary>
        public float2 LastAvatarPosition { get; private set; }

        /// <summary> How far it could walk within the horizon. </summary>
        public float LastWalkRadius { get; private set; }

        /// <summary> How far it could get by spending the dash. </summary>
        public float LastDashRadius { get; private set; }

        /// <summary> Drops the cached window. The memory stays - see ReflexLookahead's own header. </summary>
        public void Invalidate()
        {
            _levelVersion++;
            _heading = float2.zero;
            _move = float2.zero;
            _lookahead?.Invalidate();
        }

        /// <summary> Keeps the lookahead's buffers large enough for a level that grew. </summary>
        public void EnsureCapacity(FrameCapacities capacities) => _lookahead?.EnsureCapacity(capacities);

        /// <summary> This frame of bot control for <paramref name="controller"/>. Always true - see
        /// the header for why a tick it cannot decide is a stand-still rather than a hand-back. </summary>
        public bool TryGetInput(AvatarController controller, out AvatarInput input)
        {
            input = AvatarInput.None;

            if (!_playerService.IsInitialized || !_gameData.LevelState.Initialized) return true;

            EnsureLookahead();

            var tick = BuildTickContext();
            _lookahead.Advance(ref _gameData.LevelState, ref _player.LevelFrameState, tick);

            var frame = BuildFrameContext(controller);
            LastAvatarPosition = frame.AvatarPosition;
            LastWalkRadius = ReflexMath.WalkRadius(frame.WalkSpeed, _runtime.HorizonSeconds);
            LastDashRadius = ReflexMath.DashRadius(frame.WalkSpeed, frame.DashSpeed, frame.DashTime,
                _runtime.HorizonSeconds);

            if (!_lookahead.TryDecide(ref _gameData.LevelState, ref _player.LevelFrameState,
                    frame, out var decision)) return true;

            LastDecision = decision;

            // Direction mode, never target mode. The avatar keeps its own chase, clamp and step, and
            // nothing announces a cursor - so ControlService.HasCursor stays false and the in-world
            // cursor is never drawn for a player who is not there.
            // A DASH IS A SPEED BOOST YOU CAN STEER, NOT A LUNGE YOU COMMIT TO. AvatarController's
            // dash branch takes `direction` every frame and only falls back to the idle angle when
            // there is no input at all - so the bot keeps full control of WHERE it is going and loses
            // only the ability to stop. The walking response time therefore costs the most exactly
            // where it can least be afforded: at dash speed it spends about nine world units mid-turn,
            // which is what "unresponsive during a dash" looked like.
            //
            // REMOVING THE LIMIT ALTOGETHER WAS TRIED AND IS WRONG. With alpha at 1 the heading is
            // whatever the field said this frame, and a field that disagrees with itself between two
            // frames then reads as the bot convulsing rather than dodging - the sharpness arrives, and
            // so does a jitter nobody asked for. A dash therefore gets its own response time, near
            // zero rather than zero: fast enough that a turn lands inside a frame or two, slow enough
            // that one frame of noise cannot own the heading.
            var alpha = ReflexMath.SmoothingAlpha(
                frame.InDash ? _runtime.DashSteeringResponse : _runtime.SteeringResponse,
                _gameData.PlayerTime.DeltaTime);
            _heading = ReflexMath.SmoothHeading(_heading, decision.Direction, alpha);

            // The heading is smoothed, the THROTTLE is not - see ReflexMath.SmoothHeading for why the
            // two were separated. Length still means what it meant: the fraction of full speed.
            _move = _heading * math.length(decision.Direction);
            input = AvatarInput.FromDirection(_move, decision.DashPressed);
            ReportDiagnostics(decision);
            return true;
        }

        public void Dispose()
        {
            _lookahead?.Dispose();
            _lookahead = null;
        }

        // One throttled line rather than a stream, and it carries the four numbers that separate the
        // failure modes from each other: where the cost went (three phases, so "the bot is slow" can
        // be answered rather than argued), how full the horizon actually is (a permanently cold ring
        // is a different bug from a bot that dodges badly with a full one), how safe it thinks it is,
        // and how much of its dash it is spending. Off unless ReflexBotSettings asks for it.

        private void ReportDiagnostics(in ReflexDecision decision)
        {
            var interval = _runtime.DiagnosticsInterval;
            if (interval <= 0f || _lookahead == null) return;

            _diagnosticsTicks++;
            if (decision.DashPressed) _diagnosticsDashes++;

            var tickMs = _lookahead.BuildMs + _lookahead.RasterizeMs + _lookahead.DecideMs;
            _diagnosticsWorstMs = math.max(_diagnosticsWorstMs, tickMs);

            _diagnosticsClock += _gameData.PlayerTime.DeltaTime;
            if (_diagnosticsClock < interval) return;
            _diagnosticsClock = 0f;

            var impact = float.IsPositiveInfinity(decision.SecondsToImpact)
                ? "none"
                : decision.SecondsToImpact.ToString("0.000");

            BHLogger.Log<ReflexBotDriver>(
                $"horizon {_lookahead.ValidSlots}/{Horizon} stride {_lookahead.Stride} " +
                $"warm {_lookahead.IsHorizonFull} | clearance {decision.Clearance:0.00} impact {impact} " +
                $"| speed {math.length(_move):0.00} target {decision.Target} " +
                $"| dash {_diagnosticsDashes}/{_diagnosticsTicks} last {decision.DashReason} " +
                $"| ms build {_lookahead.BuildMs:0.00} raster {_lookahead.RasterizeMs:0.00} " +
                $"decide {_lookahead.DecideMs:0.00} worst {_diagnosticsWorstMs:0.00} " +
                $"builds {_lookahead.LastBuilds}");

            _diagnosticsTicks = 0;
            _diagnosticsDashes = 0;
            _diagnosticsWorstMs = 0d;
        }

        // THE PROFILE IS RE-ASKED EVERY TICK, AND THE REASON IS THAT THIS DRIVER OUTLIVES THE SCREEN
        // THAT BUILT IT. BotService keeps one driver per kind for the whole session, so whichever
        // screen asked for a reflex bot FIRST used to decide how every later one played - and the
        // menu's arena background is on by default, so the ordinary session is menu then level and
        // the RUN inherited MenuArena: a 24x14 grid with RingSlots forced to 1, i.e. no lookahead at
        // all, on the one screen whose whole design is that it has one.
        //
        // Nothing said so, which is what made it expensive. One slot fills on the tick it is asked
        // for, so the horizon reported WARM on 100% of ticks and every diagnostic read healthy; the
        // level simply played badly. A corpus run of maze took 87 hits this way.
        //
        // Invalidate is not the hook. It fires on a level starting, which happens whether or not the
        // screen changed, and it deliberately keeps the buffers - so the question is asked where the
        // answer is used instead, and the ring is rebuilt only on the ticks it actually moved.

        private void EnsureLookahead()
        {
            var profile = ResolveProfile();

            if (_lookahead != null)
            {
                if (profile == _profile) return;

                _lookahead.Dispose();
                _lookahead = null;
            }

            _profile = profile;
            _runtime = _settings.ToRuntime(profile);
            _lookahead = new ReflexLookahead(_playerSettings, _runtime, _player.Capacities);
        }

        // The launch already says which screen this is, so a profile needs nothing plumbed through:
        // the menu's arena sets its own PlayerInfo exactly as a launch screen does. What each profile
        // then changes, and why, is ReflexProfile's own header.
        //
        // An uninitialized PlayerInfo is the ordinary case rather than an error - a level opened
        // straight into the editor never went through a launch screen - and Game is the right answer
        // for it: the full ring is the only one that is correct everywhere.

        private ReflexProfile ResolveProfile() => ProfileFor(_gameData.PlayerInfo);

        /// <summary> Which profile a launch resolves to. Static so the mapping is checkable without
        /// the level, the camera and the volume a driver needs to tick. </summary>
        public static ReflexProfile ProfileFor(in LevelPlayerInfo info)
        {
            if (!info.Initialized) return ReflexProfile.Game;

            return info.LaunchSource switch
            {
                LaunchSource.Editor => ReflexProfile.EditorPreview,
                // The sandbox's hazards are the same inframe objects as the menu's, so a bot there
                // is as blind to their future and needs the same reactive profile.
                LaunchSource.MenuBackground or LaunchSource.Sandbox => ReflexProfile.MenuArena,
                _ => ReflexProfile.Game,
            };
        }

        private ReflexTickContext BuildTickContext()
        {
            ref var state = ref _gameData.LevelState;
            return new ReflexTickContext(_playData.frameLevel, _playData.speedModifier,
                _playerService.Framerate, _playerService.FrameDuration, state.Settings.Seed,
                _levelVersion, _gameData.PlayerTime);
        }

        private ReflexFrameContext BuildFrameContext(AvatarController controller)
        {
            var frameData = _player.LevelFrameState.FramePlayerData.Value;

            // GetSpeedScale is REUSED rather than restated: the bot's reach and the avatar's real
            // step have to come out of one formula, or they diverge the first time a level animates
            // its Player Size or Speed track - and the failure reads as the bot misjudging distance.
            var scale = AvatarMovement.GetSpeedScale(frameData.Size, frameData.Speed);

            return new ReflexFrameContext(controller.RunData.avatarPosition, controller.CollisionRadius,
                AvatarRules.MoveSpeed * scale, AvatarRules.DashSpeed * scale, AvatarRules.DashTime,
                controller.DashInvulnerabilityTime, controller.CanDash, controller.SinceDamage,
                controller.InDash, _heading);
        }
    }
}