using System;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Bot;
using BH.GamePlayer.Utils;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;
using UniRx;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // The host half of the bot: it owns the lookahead, feeds it this tick's context, and turns the
    // decision that comes back into the same AvatarInput any device would have produced.
    //
    // It lives HERE rather than in Services.Shared for one mechanical reason: the ring's validity is
    // decided by PlayData (speedModifier, frameLevel) and by PlayerService's lifecycle, both of which
    // are this assembly's. Services.Shared sits below Root and can see neither. BaseAvatarService -
    // the one place an input source is substituted - is this assembly's too, and both screen scopes
    // already reference it, so nothing about this needed an asmdef to change.
    //
    // What it deliberately does NOT do: decide whether the bot is on. That is the screen's question -
    // LevelPlayerInfo.AutoLevel in game, a UserSettings toggle in the editor - and it is answered by
    // each avatar service's own BotActive.

    /// <summary>
    /// Drives the bot's lookahead and hands out one <see cref="AvatarInput"/> per frame.
    /// </summary>
    public class BotService : IDisposable
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly BotSettings _settings;
        private readonly AvatarSettings _avatarSettings;

        private readonly CompositeDisposable _disposables = new();

        private BotLookahead _lookahead;
        private BotRuntimeSettings _runtime;
        private int _levelVersion;

        private int _tickedFrame = -1;
        private AvatarInput _cached = AvatarInput.None;

        // The heading, kept ACROSS frames and always unit length. The clearance field can change
        // between one frame and the next, and a bot that answers a step change with a step change
        // reads as a twitch rather than as a decision - so this is what the response time smooths.
        //
        // The THROTTLE is deliberately not kept: it is the decision's own, every tick. See
        // BotMath.SmoothHeading for what keeping them together cost.
        private float2 _heading;

        /// <summary> The last vector actually emitted - heading times throttle. Diagnostics. </summary>
        private float2 _move;

        private float _diagnosticsClock;
        private int _diagnosticsTicks;
        private int _diagnosticsDashes;
        private double _diagnosticsWorstMs;

        public BotService(GameData gameData, PlayData playData, PlayerService playerService,
            LevelPlayer player, LevelPlayerSettings playerSettings, BotSettings settings,
            AvatarSettings avatarSettings)
        {
            _gameData = gameData;
            _playData = playData;
            _playerService = playerService;
            _player = player;
            _playerSettings = playerSettings;
            _settings = settings;
            _avatarSettings = avatarSettings;

            // Every one of these means "the frame the bot cached is not the frame that will play".
            // ForceUpdated is the editor's whole surface here without this assembly learning that the
            // editor exists: an edit, an undo, a history-jump step and a reseed all route through it.
            _playerService.LevelInitialized.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _playerService.LevelStarted.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _playerService.LevelStopped.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _playerService.ForceUpdated.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _player.CapacityChanged.Subscribe(c => _lookahead?.EnsureCapacity(c)).AddTo(_disposables);
        }

        /// <summary> Whether the lookahead exists at all. False until the bot is first switched on -
        /// a session that never autoplays allocates nothing. </summary>
        public bool HasLookahead => _lookahead != null;

        /// <summary> The window's own state, for the editor's debug overlay. Null until first use. </summary>
        public BotLookahead Lookahead => _lookahead;

        /// <summary> Is the horizon behind the last decision full? </summary>
        public bool IsWarm => _lookahead is { IsWarm: true };

        /// <summary> How many slots the last decision actually saw. </summary>
        public int Horizon => _lookahead?.ValidSlots ?? 0;

        public BotDecision LastDecision { get; private set; }

        // What the last decision was made AGAINST, kept so a debug view can draw it rather than
        // recompute it. Two copies of the reach formula is exactly how such a view starts lying
        // about the thing it exists to show.

        /// <summary> Where the avatar stood when the last decision was made. </summary>
        public float2 LastAvatarPosition { get; private set; }

        /// <summary> How far it could walk within the horizon. </summary>
        public float LastWalkRadius { get; private set; }

        /// <summary> How far it could get by spending the dash. </summary>
        public float LastDashRadius { get; private set; }

        /// <summary> Drops the cached window. The memory stays - see BotLookahead's own header. </summary>
        public void Invalidate()
        {
            _levelVersion++;
            _heading = float2.zero;
            _move = float2.zero;
            _lookahead?.Invalidate();
        }

        // Asked once per frame and answered from a cache afterwards, exactly as ControlService caches
        // its own device sample and for the same reason: this is a root singleton, and on an
        // Editor -> Game round trip both avatar services can legitimately ask within one frame.

        /// <summary> This frame of bot control for <paramref name="controller"/>. </summary>
        public AvatarInput GetInput(AvatarController controller)
        {
            if (Time.frameCount == _tickedFrame) return _cached;
            _tickedFrame = Time.frameCount;
            _cached = AvatarInput.None;

            if (!_playerService.IsInitialized || !_gameData.LevelState.Initialized) return _cached;

            EnsureLookahead();

            var tick = BuildTickContext();
            _lookahead.Advance(ref _gameData.LevelState, ref _player.LevelFrameState, tick);

            var frame = BuildFrameContext(controller);
            LastAvatarPosition = frame.AvatarPosition;
            LastWalkRadius = BotMath.WalkRadius(frame.WalkSpeed, _runtime.HorizonSeconds);
            LastDashRadius = BotMath.DashRadius(frame.WalkSpeed, frame.DashSpeed, frame.DashTime,
                _runtime.HorizonSeconds);

            if (!_lookahead.TryDecide(ref _gameData.LevelState, ref _player.LevelFrameState,
                    frame, out var decision)) return _cached;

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
            var alpha = BotMath.SmoothingAlpha(
                frame.InDash ? _runtime.DashSteeringResponse : _runtime.SteeringResponse,
                _gameData.PlayerTime.DeltaTime);
            _heading = BotMath.SmoothHeading(_heading, decision.Direction, alpha);

            // The heading is smoothed, the THROTTLE is not - see BotMath.SmoothHeading for why the
            // two were separated. Length still means what it meant: the fraction of full speed.
            _move = _heading * math.length(decision.Direction);
            _cached = AvatarInput.FromDirection(_move, decision.DashPressed);
            ReportDiagnostics(decision);
            return _cached;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _lookahead?.Dispose();
            _lookahead = null;
        }

        // One throttled line rather than a stream, and it carries the four numbers that separate the
        // failure modes from each other: where the cost went (three phases, so "the bot is slow" can
        // be answered rather than argued), how full the horizon actually is (a permanently cold ring
        // is a different bug from a bot that dodges badly with a full one), how safe it thinks it is,
        // and how much of its dash it is spending. Off unless BotSettings asks for it.

        private void ReportDiagnostics(in BotDecision decision)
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

            BHLogger.Log<BotService>(
                $"horizon {_lookahead.ValidSlots}/{Horizon} stride {_lookahead.Stride} " +
                $"warm {_lookahead.IsWarm} | clearance {decision.Clearance:0.00} impact {impact} " +
                $"| speed {math.length(_move):0.00} target {decision.Target} " +
                $"| dash {_diagnosticsDashes}/{_diagnosticsTicks} last {decision.DashReason} " +
                $"| ms build {_lookahead.BuildMs:0.00} raster {_lookahead.RasterizeMs:0.00} " +
                $"decide {_lookahead.DecideMs:0.00} worst {_diagnosticsWorstMs:0.00} " +
                $"builds {_lookahead.LastBuilds}");

            _diagnosticsTicks = 0;
            _diagnosticsDashes = 0;
            _diagnosticsWorstMs = 0d;
        }

        private void EnsureLookahead()
        {
            if (_lookahead != null) return;

            // Half the horizon in the editor: it scrubs constantly, so most of a full ring there is
            // rebuild that is thrown away before it is ever read.
            var editorPreview = _gameData.PlayerInfo.Initialized
                                && _gameData.PlayerInfo.LaunchSource == LaunchSource.Editor;

            _runtime = _settings.ToRuntime(editorPreview);
            _lookahead = new BotLookahead(_playerSettings, _runtime, _player.Capacities);
        }

        private BotTickContext BuildTickContext()
        {
            ref var state = ref _gameData.LevelState;
            return new BotTickContext(_playData.frameLevel, _playData.speedModifier,
                _playerService.Framerate, _playerService.FrameDuration, state.Settings.Seed,
                _levelVersion, _gameData.PlayerTime);
        }

        private BotFrameContext BuildFrameContext(AvatarController controller)
        {
            var settings = _avatarSettings.ControllerSettings;
            var frameData = _player.LevelFrameState.FramePlayerData.Value;

            // GetSpeedScale is REUSED rather than restated: the bot's reach and the avatar's real
            // step have to come out of one formula, or they diverge the first time a level animates
            // its Player Size or Speed track - and the failure reads as the bot misjudging distance.
            var scale = AvatarController.GetSpeedScale(frameData.Size, frameData.Speed,
                settings.sizeSpeedInfluence);

            return new BotFrameContext(controller.RunData.avatarPosition, controller.CollisionRadius,
                settings.moveSpeed * scale, settings.dashSpeed * scale, settings.dashTime,
                controller.DashInvulnerabilityTime, controller.CanDash, controller.SinceDamage,
                controller.InDash, _heading);
        }
    }
}
