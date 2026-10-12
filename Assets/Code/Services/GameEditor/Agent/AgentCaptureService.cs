using System;
using System.Collections.Generic;
using System.Threading;
using BH.GamePlayer;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Agent.Messages;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.VideoExport;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using UniRx;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> The pictures a capture took and where it left the playhead. </summary>
    public sealed class AgentCaptureRun
    {
        /// <summary> One image per requested frame, row 0 on top. </summary>
        public List<Raster> Images { get; } = new();

        /// <summary> What the capture did with the playhead at the end. </summary>
        public AgentPlayheadOutcome Outcome { get; set; }
    }

    // Takes no busy slot: a capture writes nothing. The slot being taken (a save, an export starting) is an
    // author interruption like any other and preempts it. The sequence and its timing: the plan's S3.

    /// <summary> Real renders of chosen frames through the SHARED playhead, as Video Export takes them: seek,
    /// overlays hidden, the level camera, <see cref="AgentRules.EffectSettleFrames"/> renders, the last one
    /// kept. The author's touch aborts it with <c>preempted</c> and keeps the playhead where they put it.
    /// </summary>
    public sealed class AgentCaptureService : IDisposable
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _player;
        private readonly LevelPlayer _levelPlayer;
        private readonly EditorPreviewModeService _preview;
        private readonly UserActivityMonitor _activity;
        private readonly BusyGateService _busy;
        private readonly VideoExportService _export;
        private readonly Camera _camera;
        private readonly CancellationTokenSource _lifetime = new();

        public AgentCaptureService(GameData gameData, PlayData playData, PlayerService player, LevelPlayer levelPlayer,
            EditorPreviewModeService preview, UserActivityMonitor activity, BusyGateService busy,
            VideoExportService export, Camera camera)
        {
            _gameData = gameData;
            _playData = playData;
            _player = player;
            _levelPlayer = levelPlayer;
            _preview = preview;
            _activity = activity;
            _busy = busy;
            _export = export;
            _camera = camera;
        }

        /// <summary> True while a capture or a playback holds the playhead. </summary>
        public bool IsCapturing { get; private set; }

        /// <summary> The level camera's aspect as of the last built frame. </summary>
        public float CameraAspect
        {
            get
            {
                ref var frame = ref _levelPlayer.LevelFrameState;
                return frame.Initialized
                    ? AgentCaptureMath.UsableAspect(frame.FrameInstances.CameraTransform.Aspect)
                    : AgentCaptureMath.FallbackAspect;
            }
        }

        /// <summary> The frame under the playhead, from its time. </summary>
        public int PlayheadFrame => FrameUtils.ToFrame(_playData.timeLevel, _gameData.Level.Settings.Fps);

        /// <summary> Whether the level is playing. </summary>
        public bool Playing => _playData.playLevel;

        /// <summary> <c>busy</c> while the busy slot is taken, <c>user_busy</c> while the author is busy or
        /// another capture runs. </summary>
        public void CheckIdle()
        {
            if (_busy.IsBusy || _export.IsRunning)
                throw new AgentException(AgentErrorCode.Busy, "A save or an export is running; retry in a moment.");

            if (IsCapturing)
                throw new AgentException(AgentErrorCode.UserBusy, "Another capture is running; retry when it ends.",
                    new AgentErrorData { Reason = "capturing" });

            var reason = _activity.BusyReason;
            if (reason == null) return;

            throw new AgentException(AgentErrorCode.UserBusy, reason == UserActivityMonitor.Playing
                    ? "The editor is playing. playback_set with playing false pauses it; if the author is " +
                      "watching on purpose, ask first."
                    : $"The author is busy ({reason.Replace('_', ' ')}); retry when they stop.",
                new AgentErrorData { Reason = reason });
        }

        /// <summary> Moves the playhead to <paramref name="frame"/>, paused, for the AI. Refused like a
        /// capture. </summary>
        public void Seek(int frame)
        {
            CheckIdle();
            new PlayDataPlayhead(_playData, _player, _gameData).SeekPaused(frame);
        }

        // A pause is not fighting the author: the editor plays a level the moment it opens, and an AI that
        // cannot stop it can never capture. Only hands on the editor (drag, scrub, typing) refuse.

        /// <summary> Plays or pauses the editor, from <paramref name="frame"/> when given. </summary>
        public void SetPlayback(bool playing, int? frame)
        {
            if (_busy.IsBusy || _export.IsRunning)
                throw new AgentException(AgentErrorCode.Busy, "A save or an export is running; retry in a moment.");

            if (IsCapturing || _activity.IsHandsBusy)
            {
                var reason = IsCapturing ? "capturing" : _activity.BusyReason;
                throw new AgentException(AgentErrorCode.UserBusy,
                    $"The author is busy ({reason?.Replace('_', ' ')}); retry when they stop.",
                    new AgentErrorData { Reason = reason });
            }

            var playhead = new PlayDataPlayhead(_playData, _player, _gameData);
            if (frame.HasValue) playhead.SeekPaused(frame.Value);

            if (playing) playhead.Play();
            else playhead.Pause();
        }

        /// <summary> Renders every frame in <paramref name="frames"/>, in order, at
        /// <paramref name="width"/> x <paramref name="height"/>, then returns or leaves the playhead per
        /// <paramref name="after"/>. One preempt aborts the whole run. </summary>
        /// <exception cref="AgentException"> <c>preempted</c>, <c>user_busy</c>, <c>busy</c>, or
        /// <c>internal</c> on a timeout or a failed readback. </exception>
        public async UniTask<AgentCaptureRun> CaptureAsync(IReadOnlyList<int> frames, int width, int height,
            PlayheadAfterCapture after, CancellationToken token, float4? region = null)
        {
            CheckIdle();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(AgentRules.CaptureTimeoutSeconds));
            var cancel = timeout.Token;

            var grip = new AgentPlayheadGrip(new PlayDataPlayhead(_playData, _player, _gameData), after);
            var run = new AgentCaptureRun();
            VideoFrameCapture capture = null;
            IsCapturing = true;

            using var interrupted = _activity.Interrupted.Subscribe(_ => grip.Preempt());

            try
            {
                grip.Take();
                _preview.SetExporting(true);
                capture = new VideoFrameCapture { Region = region };
                capture.Begin(_camera, width, height, postProcessing: true);

                for (var index = 0; index < frames.Count; index++)
                {
                    // Seeking early in the frame lets the player's own Update build it before it renders; the
                    // first seek too, or its texts still show the frame the playhead came from.
                    await UniTask.Yield(PlayerLoopTiming.EarlyUpdate);
                    Check(grip, cancel, token);
                    grip.Seek(frames[index]);

                    for (var render = 0; render < AgentRules.EffectSettleFrames; render++)
                    {
                        await UniTask.Yield(PlayerLoopTiming.PostLateUpdate);
                        Check(grip, cancel, token);

                        capture.Apply(_levelPlayer.LevelFrameState);
                        if (render == AgentRules.EffectSettleFrames - 1) capture.Capture(index);
                    }

                    run.Images.Add(await ReadBack(capture, index, width, height, grip, cancel, token));
                }
            }
            finally
            {
                if (capture != null) capture.SetRendering(false);
                capture?.Dispose();

                // An export that started in the gap owns the overlays now; it clears them itself.
                if (!_export.IsRunning) _preview.SetExporting(false);

                run.Outcome = grip.Release();
                IsCapturing = false;
            }

            return run;
        }

        /// <summary> Plays [<paramref name="from"/>, <paramref name="to"/>] in real time for the author to
        /// hear, then returns or leaves the playhead per <paramref name="after"/>; the loop range is off
        /// while it plays. Refused and preempted like a capture. </summary>
        /// <exception cref="AgentException"> <c>preempted</c>, <c>user_busy</c>, <c>busy</c>, or
        /// <c>internal</c> when it outlives its own length. </exception>
        public async UniTask<AgentPlayheadOutcome> PlayAsync(int from, int to, PlayheadAfterCapture after,
            CancellationToken token)
        {
            CheckIdle();

            var speed = Math.Max(0.01f, _playData.speedModifier);
            var limit = (to - from + 1) / (double)_gameData.Level.Settings.Fps / speed +
                        AgentRules.CaptureTimeoutSeconds;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(limit));
            var cancel = timeout.Token;

            var run = new AgentPlayRun(new PlayDataPlayhead(_playData, _player, _gameData), after, from, to);
            var loop = _playData.loopRangeActive;
            IsCapturing = true;

            using var interrupted = _activity.Interrupted.Subscribe(_ => run.Preempt());
            var hold = _activity.HoldPlayback();
            try
            {
                _playData.loopRangeActive = false;
                run.Start();

                while (true)
                {
                    await UniTask.Yield(PlayerLoopTiming.PostLateUpdate);
                    var state = run.Tick(_activity.IsAuthorBusy || _export.IsRunning);
                    if (state == AgentPlayState.Finished) break;
                    if (state == AgentPlayState.Preempted)
                        throw new AgentException(AgentErrorCode.Preempted,
                            "The author touched the editor during playback; it stopped there and the playhead " +
                            "stays where they put it.");

                    if (!cancel.IsCancellationRequested) continue;
                    token.ThrowIfCancellationRequested();

                    BHLogger.LogWarning<AgentCaptureService>("playback outlived its length or the editor scope");
                    throw new AgentException(AgentErrorCode.Internal,
                        $"The playback did not finish within {Math.Ceiling(limit)} s.");
                }
            }
            finally
            {
                LastPlayOutcome = run.Release();
                hold.Dispose();
                _playData.loopRangeActive = loop;
                IsCapturing = false;
            }

            return LastPlayOutcome;
        }

        /// <summary> What the last <see cref="PlayAsync"/> left the playhead doing. </summary>
        public AgentPlayheadOutcome LastPlayOutcome { get; private set; }

        /// <summary> Whether the editor's own mute is on, so a playback is silent. </summary>
        public bool AudioMuted => _levelPlayer.AudioMuted;

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        private async UniTask<Raster> ReadBack(VideoFrameCapture capture, int index, int width, int height,
            AgentPlayheadGrip grip, CancellationToken cancel, CancellationToken token)
        {
            while (capture.Delivered <= index)
            {
                capture.Flush();
                if (capture.Delivered > index) break;
                if (capture.Failure != null)
                    throw new AgentException(AgentErrorCode.Internal, $"The capture failed: {capture.Failure}");

                await UniTask.Yield(PlayerLoopTiming.Update);
                Check(grip, cancel, token);
            }

            if (!capture.Frames.TryTake(out var item))
                throw new AgentException(AgentErrorCode.Internal, $"The capture of image {index} was lost.");

            try
            {
                return new Raster(width, height, AgentCaptureMath.FlipRows(item.Data, width, height, opaque: true));
            }
            finally
            {
                capture.Return(item.Data);
            }
        }

        private void Check(AgentPlayheadGrip grip, CancellationToken cancel, CancellationToken token)
        {
            // Interrupted arrives a tick late; the state itself is read here too, before anything moves.
            if (_activity.IsAuthorBusy) grip.Preempt();

            if (grip.Preempted)
                throw new AgentException(AgentErrorCode.Preempted,
                    "The author touched the editor during the capture; the playhead stays where they put it.");

            if (!cancel.IsCancellationRequested) return;
            token.ThrowIfCancellationRequested();

            BHLogger.LogWarning<AgentCaptureService>("capture outlived its timeout or the editor scope");
            throw new AgentException(AgentErrorCode.Internal,
                $"The capture did not finish within {AgentRules.CaptureTimeoutSeconds} s.");
        }

        // VideoExportSession's restore, minus what a still never touches (seed, speed, audio, loop range).
        private sealed class PlayDataPlayhead : IAgentTransport
        {
            private readonly PlayData _playData;
            private readonly PlayerService _player;
            private readonly GameData _gameData;

            public PlayDataPlayhead(PlayData playData, PlayerService player, GameData gameData)
            {
                _playData = playData;
                _player = player;
                _gameData = gameData;
            }

            public float Time => _playData.timeLevel;

            public bool Playing => _playData.playLevel;

            public int Frame => FrameUtils.ToFrame(_playData.timeLevel, _gameData.Level.Settings.Fps);

            public void Play() => _player.Resume();

            // The editor's own pause: PlayerService.Pause is the game's and would also stop the inframe services.
            public void Pause() => _playData.playLevel = false;

            public void SeekPaused(int frame)
            {
                _playData.playLevel = false;
                _player.SeekFrame(Math.Max(BH.SDK.Rules.FrameRules.MinFrame, frame));
            }

            public void Restore(float time, bool playing)
            {
                if (!_gameData.ValidLevel) return;

                _playData.playLevel = playing;
                _playData.timeLevel = time;
                _player.ForceUpdate();
            }
        }
    }
}