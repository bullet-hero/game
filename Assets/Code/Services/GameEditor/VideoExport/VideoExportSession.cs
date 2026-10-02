using System;
using System.Threading;
using BH.GamePlayer;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.VideoExport.Models;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.SDK.Models.Enums.Settings;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Services.GameEditor.VideoExport
{
    // THE STEPPING CONTRACT. Output frame k shows level time TimeOf(k), and the simulation reaches it
    // exactly rather than by accumulation: Time.captureDeltaTime fixes the engine's delta, and at the
    // end of every engine frame this writes PlayData.timeLevel = time of the NEXT step - delta, so the
    // next PlayerService.Tick (ProcessTime adds one delta) lands on it. A long level therefore carries
    // no float drift - each step's time is computed from its index, never summed.
    //
    // SUBSTEPS, AND WHY THEY ARE NOT OPTIONAL. The engine's delta is also the avatar's and the bot's,
    // so a 24 fps video stepped once per output frame would play the bot at a 1/24 s step where the
    // game plays it near 1/60 - a different, coarser run. Below VideoExportSettings.MinSimulationRate
    // every output frame is therefore simulated in SubstepsFor(fps) equal engine frames and only the
    // last of them is captured; the export camera renders nothing on the others. Real time never
    // enters any of it, which is why a slow machine renders the same video, only later.
    //
    // ONE ENGINE FRAME, IN ORDER (VContainer's PlayerLoopHelper: PostLateTick is a subsystem inserted
    // in PreLateUpdate right after ScriptRunBehaviourLateUpdate - after every Update and LateUpdate,
    // before rendering, which happens in PostLateUpdate):
    //   Update        PlayerService.Tick simulates TimeOf(k)
    //   PostLateTick  Step(): place the export camera from this frame's LevelFrameState, arm the
    //                 capture of index k, then write the time of k + 1
    //   render        the export camera renders; its end-of-render readback carries index k
    // If frame k of a test level does not show the level frame containing TimeOf(k), this order is
    // what is wrong - never add an offset by trial.
    //
    // THE SIMULATION IS NEVER PAUSED for the encoder: backpressure blocks the main thread inside
    // Step instead. Pausing would advance the avatar's inframe clock without the level, and the bot
    // would see a different run than the one being recorded.
    //
    // A HOLD IS THE ONE EXCEPTION, and it happens before anything counts: the warm bot bakes its
    // route against the live level after the seed is applied (its key carries the seed), with the
    // level frozen on the first pre-roll step and NO avatar yet - a warm bot without a route declines,
    // and a declining bot hands the avatar to whoever holds the controls. The avatar is created when
    // the hold is released, and the warm-up frames start over from there.
    //
    // EVERYTHING TOUCHED IS CAPTURED FIRST AND RESTORED IN REVERSE, on every path - done, cancelled,
    // failed, thrown. Re-asserted every step too (loop off, playing, speed 1): the editor's own panels
    // write those on selection and tab changes, and the window covering them is not a guarantee.

    /// <summary> One export's grip on the editor: state taken over, the level stepped one output
    /// frame per engine frame, everything put back on <see cref="Dispose"/>. </summary>
    public sealed class VideoExportSession : IDisposable
    {
        private const int WarmupFrames = 3;

        private readonly PlayData _playData;
        private readonly PlayerService _player;
        private readonly LevelPlayer _levelPlayer;
        private readonly EditorAvatarService _avatar;
        private readonly EditorPreviewModeService _preview;
        private readonly VideoFrameCapture _capture;
        private readonly VideoExportSettings _settings;
        private readonly VideoExportTimeline _timeline;
        private readonly int _levelFps;

        private bool _begun;
        private bool _disposed;
        private int _warmup = WarmupFrames;
        private readonly int _substeps;
        private readonly long _lastStep;
        private long _n;
        private float _delta;

        // Captured state.
        private float _captureDeltaTime;
        private int _targetFrameRate;
        private int _vSyncCount;
        private bool _runInBackground;
        private UnityEngine.Random.State _randomState;
        private float _timeLevel;
        private bool _playLevel;
        private float _speedModifier;
        private bool _loopRangeActive;
        private bool _audioMuted;
        private float _gameVolume;
        private float _listenerVolume;
        private bool _postProcessingActive;
        private bool _effectsActive;
        private uint _seed;
        private BotKind? _avatarOverride;

        public VideoExportSession(PlayData playData, PlayerService player, LevelPlayer levelPlayer,
            EditorAvatarService avatar, EditorPreviewModeService preview, VideoFrameCapture capture,
            VideoExportSettings settings, VideoExportTimeline timeline, int levelFps)
        {
            _playData = playData;
            _player = player;
            _levelPlayer = levelPlayer;
            _avatar = avatar;
            _preview = preview;
            _capture = capture;
            _settings = settings;
            _timeline = timeline;
            _levelFps = levelFps;
            _substeps = VideoExportSettings.SubstepsFor(settings.Fps);
            _n = -(long)timeline.PrerollFrames * _substeps;
            _lastStep = (long)(timeline.FrameCount - 1) * _substeps;
        }

        /// <summary> Who plays: anything but none or warm is the reflex bot. </summary>
        public BotKind Bot => _settings.BotKind is BotKind.None or BotKind.Warm ? _settings.BotKind : BotKind.Reflex;

        /// <summary> Engine frames per output frame. </summary>
        public int Substeps => _substeps;

        /// <summary> Output frames armed so far (pre-roll excluded). </summary>
        public int Captured => (int)Math.Max(0, Math.Min((_n + _substeps - 1) / _substeps, _timeline.FrameCount));

        /// <summary> Whether pre-roll or warm-up is still running. </summary>
        public bool InPreroll => _warmup > 0 || _n < 0;

        /// <summary> Whether the level is frozen for a bake; see the header. </summary>
        public bool Holding { get; private set; }

        /// <summary> Every output frame has been armed; the last one renders this engine frame. </summary>
        public bool IsDone { get; private set; }

        /// <summary> The seed the export renders with. </summary>
        public uint Seed { get; private set; }

        /// <summary> Whether the level is playing in real time for the sound pass. </summary>
        public bool Realtime { get; private set; }

        /// <summary> Takes the editor over and seeks to the pre-roll start. Main thread. </summary>
        public void Begin()
        {
            _captureDeltaTime = Time.captureDeltaTime;
            _targetFrameRate = Application.targetFrameRate;
            _vSyncCount = QualitySettings.vSyncCount;
            _runInBackground = Application.runInBackground;
            _randomState = UnityEngine.Random.state;
            _timeLevel = _playData.timeLevel;
            _playLevel = _playData.playLevel;
            _speedModifier = _playData.speedModifier;
            _loopRangeActive = _playData.loopRangeActive;
            _audioMuted = _levelPlayer.AudioMuted;
            _gameVolume = _levelPlayer.GameVolume;
            _listenerVolume = AudioListener.volume;
            _postProcessingActive = _levelPlayer.PostProcessingActive;
            _effectsActive = _levelPlayer.EffectsActive;
            _seed = _player.CurrentSeed;
            _avatarOverride = _avatar.ExportOverride;
            _begun = true;

            Application.runInBackground = true;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;

            Seed = _settings.Seed != BH.SDK.Rules.LevelRules.NullSeed ? _player.ApplySeed(_settings.Seed) : _seed;
            UnityEngine.Random.InitState(unchecked((int)Seed));

            // Muted for the whole frame pass: the engine plays the level at render speed rather than
            // real time. The sound is either mixed offline or recorded in a pass of its own
            // (BeginRealtimeAudio, EngineAudioPass).
            _levelPlayer.AudioMuted = true;
            _levelPlayer.PostProcessingActive = _settings.PostProcessing;
            _levelPlayer.EffectsActive = _settings.Effects;
            Holding = Bot == BotKind.Warm;
            _avatar.ExportOverride = Holding ? BotKind.None : Bot;
            _preview.SetExporting(true);

            _delta = (float)(1d / ((double)_settings.Fps * _substeps));
            Time.captureDeltaTime = _delta;

            Seek();
        }

        // THE SOUND PASS PLAYS THE LEVEL AGAIN, IN REAL TIME, after the last frame: the engine's own
        // mixer only runs at the speed of the audio device, and AudioRenderer - the offline way round
        // that - delivered no samples at all in an IL2CPP player (2026-10-03). Nothing visual matters
        // here, so the export camera, effects, post-processing and the avatar are all switched off;
        // the level plays at full volume into EngineAudioPass's tap, which keeps the speakers silent.

        /// <summary> Switches the session to the real-time sound pass, playing from
        /// <paramref name="fromTime"/>. Main thread, after the frame pass is done. </summary>
        public void BeginRealtimeAudio(double fromTime)
        {
            if (!_begun) return;
            Realtime = true;

            Time.captureDeltaTime = 0f;
            _capture.SetRendering(false);
            _avatar.ExportOverride = BotKind.None;
            _levelPlayer.EffectsActive = false;
            _levelPlayer.PostProcessingActive = false;

            _levelPlayer.GameVolume = 1f;
            AudioListener.volume = 1f;
            _levelPlayer.AudioMuted = false;

            _player.SeekFrame(FrameUtils.ToFrame((float)fromTime, _levelFps));
            Assert();
            _playData.timeLevel = (float)fromTime;
        }

        /// <summary> Re-asserts playback during the sound pass: the editor's own panels write loop,
        /// play and speed on selection changes. </summary>
        public void KeepPlaying() => Assert();

        /// <summary> Mutes the level before the sound pass lets go of the output, so the frames
        /// between the last one recorded and the hand-back are never heard. </summary>
        public void SilenceLevel()
        {
            if (_begun) _levelPlayer.AudioMuted = true;
        }

        /// <summary> Ends a hold: the avatar appears now, and the run seeks back to its first step,
        /// since a bake may have left the level's state anywhere. Main thread. </summary>
        public void Release()
        {
            if (!Holding) return;
            Holding = false;
            _avatar.ExportOverride = Bot;
            _warmup = WarmupFrames;
            Seek();
        }

        private void Seek()
        {
            var first = _timeline.SubstepTimeOf(_n, _substeps);
            _player.SeekFrame(FrameUtils.ToFrame((float)first, _levelFps));
            Assert();
            _playData.timeLevel = (float)(first - _delta);
        }

        /// <summary> One engine frame of the export; call from PostLateTick. False once done. </summary>
        public bool Step(in LevelFrameState frame, CancellationToken token)
        {
            if (!_begun || IsDone) return false;

            if (Holding)
            {
                _capture.Apply(frame, render: false);
                _playData.playLevel = false;
                return true;
            }

            Assert();

            if (_warmup > 0)
            {
                // The same time again: resources, effect graphs and the avatar settle on the first
                // pre-roll step before anything counts.
                _capture.Apply(frame, render: false);
                _warmup--;
                _playData.timeLevel = (float)(_timeline.SubstepTimeOf(_n, _substeps) - _delta);
                return true;
            }

            // Only the step that lands ON an output frame is drawn and captured.
            var onFrame = _n >= 0 && _n % _substeps == 0;
            _capture.Apply(frame, render: onFrame);
            if (onFrame) _capture.Capture((int)(_n / _substeps));

            if (_n >= _lastStep)
            {
                IsDone = true;
                _playData.playLevel = false;
                return false;
            }

            _n++;
            if (onFrame) _capture.WaitForSpace(token);
            _playData.timeLevel = (float)(_timeline.SubstepTimeOf(_n, _substeps) - _delta);
            return true;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (!_begun) return;

            _preview.SetExporting(false);
            _avatar.ExportOverride = _avatarOverride;
            _levelPlayer.EffectsActive = _effectsActive;
            _levelPlayer.PostProcessingActive = _postProcessingActive;
            // THE MUTE COMES BACK TWO FRAMES LATER. The sources are still playing at the last exported
            // moment until AudioProvider sees the restored playhead, and unmuting now let that moment
            // out of the speakers as a short burst after every export (both runs of the first IL2CPP
            // build).
            var levelPlayer = _levelPlayer;
            var muted = _audioMuted;
            levelPlayer.AudioMuted = true;
            UniTask.DelayFrame(2).ContinueWith(() => levelPlayer.AudioMuted = muted).Forget();
            _levelPlayer.GameVolume = _gameVolume;
            AudioListener.volume = _listenerVolume;
            _player.RestoreSeed(_seed);

            _playData.loopRangeActive = _loopRangeActive;
            _playData.speedModifier = _speedModifier;
            _playData.playLevel = _playLevel;
            _playData.timeLevel = _timeLevel;
            _player.ForceUpdate();

            UnityEngine.Random.state = _randomState;
            Application.runInBackground = _runInBackground;
            QualitySettings.vSyncCount = _vSyncCount;
            Application.targetFrameRate = _targetFrameRate;
            Time.captureDeltaTime = _captureDeltaTime;
        }

        private void Assert()
        {
            _playData.loopRangeActive = false;
            _playData.playLevel = true;
            _playData.speedModifier = 1f;
        }
    }
}
