using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.VideoExport.Audio;
using BH.Services.GameEditor.VideoExport.Ffmpeg;
using BH.Services.GameEditor.VideoExport.Models;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using BH.Shared.Localization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.GameEditor.VideoExport
{
    // ONE EXPORT AT A TIME, AND IT IS A WRITE: it takes the single busy slot for its whole length
    // (root CLAUDE.md, Conventions), so nothing else can save, autosave or export underneath it.
    //
    // THE ORDER OF ONE RUN, and the reason each step is where it is:
    //   1. busy slot, ffmpeg probe, validation, range - all refusable with nothing touched yet;
    //   2. paths: the job's temp folder under recordings/<level id>/.tmp, crash leftovers swept;
    //   3. capture camera, ffmpeg pass 1, the session (which takes the editor over), the warm bot's
    //      bake if it plays (after the seed, which its route is keyed on), the audio envelopes (they
    //      need the session's seed too), the encoder thread;
    //   4. PostLateTick steps the session one output frame per engine frame until every frame is
    //      armed, then readbacks are flushed until every frame has reached the encoder;
    //   5. the editor is handed back, then the WAV is mixed and ffmpeg finishes, off the main thread.
    // Every exit - done, cancelled, failed, thrown - runs the same finally: session restored,
    // capture released, encoder aborted if it did not finish, temp folder removed.
    //
    // THE SOUND COMES FROM ONE OF TWO PLACES. The tracks are re-mixed offline (OfflineAudioMixer) -
    // fast, exact in time, without their effects. When the level HAS active track effects and
    // EngineAudio is on (the default), the level's sound plays in real time on GamePlayer's audio
    // clock WHILE the frames render, and the engine's own output is recorded (EngineAudioPass) -
    // every effect exactly as the game plays it. The run then takes the longer of the render and the
    // range's length, never their sum. SoundAfterFrames moves the recording after the last frame
    // instead (the level frozen, the sound alone on the clock), for a level whose render is heavy
    // enough to make the parallel sound stutter. A pass that records nothing falls back to the
    // offline mix with a warning.
    //
    // A SOUND-ONLY FORMAT SKIPS 3 AND 4 ENTIRELY: no camera, no session, nothing stepped - the mix
    // is computed from the level's data alone, which is the whole reason it can be.
    //
    // ERRORS NEVER LEAVE THIS CLASS AS EXCEPTIONS (the plan's error-handling amendment): RunAsync
    // returns false, Progress carries the text, UserLogger shows it, BHLogger keeps the stack.

    /// <summary> Runs a video export of the open level. </summary>
    public sealed class VideoExportService : IPostLateTickable, IDisposable
    {
        public const string LocalSection = "video-export";

        public const string DoneKey = "editor_video-export_done";
        public const string FailedKey = "editor_video-export_failed";
        public const string NotReadyKey = "editor_video-export_ffmpeg-not-ready";
        public const string NoPresetKey = "editor_video-export_error_preset";
        public const string BakeFailedKey = "editor_video-export_error_bake";
        public const string NoSoundKey = "editor_video-export_error_no-sound";
        public const string EngineAudioFallbackKey = "editor_video-export_engine-audio-fallback";

        /// <summary> How long one slice of the warm bot's bake may take before the window gets the
        /// frame back - the same number the game's loading screen gives it. </summary>
        private const double BakeSliceMs = 8d;

        /// <summary> Resolution of the Baking progress, which reports a fraction. </summary>
        private const int BakeSteps = 1000;

        /// <summary> How long the sound plays past the range's end, so the last frames of the mix
        /// are on the tap before it stops. </summary>
        private const double SoundPassTail = 0.3d;

        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _player;
        private readonly LevelPlayer _levelPlayer;
        private readonly RegistryManager _registry;
        private readonly LocalizationService _localization;
        private readonly EditorAvatarService _avatar;
        private readonly EditorPreviewModeService _preview;
        private readonly FfmpegProbe _probe;
        private readonly LocalSettingsService _local;
        private readonly BusyGateService _busy;
        private readonly UserLogger _userLogger;
        private readonly Camera _camera;
        private readonly ILocalizedText _loc;
        private readonly BotService _bots;

        private readonly Subject<VideoExportProgress> _progress = new();

        private VideoExportSession _session;
        private VideoFrameCapture _capture;
        private CancellationTokenSource _cancel;
        private Stopwatch _clock;
        private int _frameCount;
        private float _sound = VideoExportProgress.NoSound;
        private double _soundFrom;
        private double _soundEnd;

        public VideoExportService(GameData gameData, PlayData playData, PlayerService player, LevelPlayer levelPlayer,
            RegistryManager registry, LocalizationService localization, EditorAvatarService avatar,
            EditorPreviewModeService preview, FfmpegProbe probe, LocalSettingsService local, BusyGateService busy,
            UserLogger userLogger, Camera camera, ILocalizedText loc, BotService bots)
        {
            _bots = bots;
            _gameData = gameData;
            _playData = playData;
            _player = player;
            _levelPlayer = levelPlayer;
            _registry = registry;
            _localization = localization;
            _avatar = avatar;
            _preview = preview;
            _probe = probe;
            _local = local;
            _busy = busy;
            _userLogger = userLogger;
            _camera = camera;
            _loc = loc;
        }

        /// <summary> Every stage change and, while rendering, every frame. Main thread. </summary>
        public IObservable<VideoExportProgress> Progress => _progress;

        public bool IsRunning { get; private set; }

        /// <summary> The texture of the frame being rendered, for the window's preview. </summary>
        public Texture Preview => _capture?.Preview;

        /// <summary> Whether the last export's level had DSP effects the offline mix leaves out. </summary>
        public bool LastHadDspEffects { get; private set; }

        /// <summary> The parameters the author last used, from <c>local.json</c>. </summary>
        public VideoExportSettings LastSettings
        {
            get
            {
                var settings = _local.Get(LocalSection, VideoExportSettings.Default);
                settings.Range = VideoExportRange.WholeLevel;
                return settings;
            }
        }

        /// <summary> Where the default output of this level would go right now. Null without a level. </summary>
        public string DefaultOutput(VideoPreset preset)
        {
            if (!_gameData.MetaInfo.IsValid() || !preset.IsValid) return null;
            return RecordingPaths.DefaultOutput(RecordingsRoot, LevelGuid, LevelName, preset, DateTime.Now);
        }

        /// <summary> This level's recordings folder. </summary>
        public string LevelRecordingsFolder =>
            _gameData.MetaInfo.IsValid() ? RecordingPaths.LevelDir(RecordingsRoot, LevelGuid) : null;

        /// <summary> Cancels a running export; it ends at its next step. </summary>
        public void Cancel() => _cancel?.Cancel();

        /// <summary> Exports the open level. False on refusal, cancel or failure - never throws. </summary>
        public async UniTask<bool> RunAsync(VideoExportSettings settings, string outputPathOrNull)
        {
            if (IsRunning) return false;
            if (!_busy.TryEnter(out var slot)) return false;

            using var busySlot = slot;
            IsRunning = true;
            _cancel = new CancellationTokenSource();
            _clock = Stopwatch.StartNew();
            _sound = VideoExportProgress.NoSound;
            var token = _cancel.Token;

            FfmpegEncoder encoder = null;
            EngineAudioPass sound = null;
            Thread encoderThread = null;
            string encoderFailure = null;
            string tempFolder = null;
            var finished = false;

            try
            {
                Report(VideoExportStage.Preparing, 0, 0);

                var probe = await _probe.EnsureAsync();
                if (!probe.IsOk) return Fail(_loc.Get(NotReadyKey));
                if (!settings.TryValidate(out var errorKey)) return Fail(_loc.Get(errorKey));
                if (!_gameData.ValidLevel || !_gameData.MetaInfo.IsValid()) return Fail("No level is open.");

                var preset = probe.FindPreset(settings.PresetId);
                if (!preset.IsValid) return Fail(_loc.Get(NoPresetKey));

                var levelFps = _gameData.Level.Settings.Fps;
                ResolveRange(settings, out var startFrame, out var endBoundary);
                var timeline = new VideoExportTimeline(startFrame, endBoundary, levelFps, settings.Fps,
                    settings.PrerollSeconds);
                _frameCount = timeline.FrameCount;

                var remembered = settings;
                remembered.Range = VideoExportRange.WholeLevel;
                _local.Set(LocalSection, remembered);

                var job = Guid.NewGuid();
                RecordingPaths.SweepTemp(RecordingsRoot, LevelGuid, job);
                tempFolder = RecordingPaths.TempDir(RecordingsRoot, LevelGuid, job);
                Directory.CreateDirectory(tempFolder);

                var output = string.IsNullOrEmpty(outputPathOrNull) ? DefaultOutput(preset) : outputPathOrNull;
                var exportJob = new VideoExportJob(settings, preset, output, tempFolder, timeline.FrameCount);

                if (preset.IsAudioOnly)
                {
                    encoder = new FfmpegEncoder(probe.Path, exportJob);
                    encoder.Begin();
                    Report(VideoExportStage.Encoding, 0, 0);

                    var wavOnly = Path.Combine(tempFolder, "audio.wav");
                    var soundTracks = PrepareSoundOnly(settings, timeline, levelFps);
                    if (soundTracks.Count == 0) return Fail(_loc.Get(NoSoundKey));

                    await UniTask.RunOnThreadPool(() => WriteWav(wavOnly, soundTracks, timeline, token),
                        cancellationToken: token);
                    var soundEncoder = encoder;
                    await UniTask.RunOnThreadPool(
                        () => soundEncoder.Finish(wavOnly, stage => ReportFromPool(stage), token),
                        cancellationToken: token);
                    await UniTask.SwitchToMainThread();

                    finished = true;
                    Report(VideoExportStage.Done, 0, 0);
                    LastOutput = output;
                    _userLogger.InfoKey(DoneKey, output);
                    return true;
                }

                _capture = new VideoFrameCapture();
                _capture.Begin(_camera, settings.Width, settings.Height, settings.PostProcessing);

                encoder = new FfmpegEncoder(probe.Path, exportJob);
                encoder.Begin();

                _session = new VideoExportSession(_playData, _player, _levelPlayer, _avatar, _preview, _capture,
                    settings, timeline, levelFps);
                _session.Begin();

                if (_session.Holding)
                {
                    Report(VideoExportStage.Baking, 0, BakeSteps);
                    await _bots.PrepareAsync(BotKind.Warm, new BakeHost(this), token);
                    if (token.IsCancellationRequested) return Cancelled();
                    if (_bots.Warm.Outcome != BotPrebakeOutcome.Ready) return Fail(_loc.Get(BakeFailedKey));
                    _session.Release();
                }

                System.Collections.Generic.List<MixTrack> tracks = null;
                LastHadDspEffects = false;
                // Prepared even when the engine records: a pass that records nothing falls back to it.
                if (settings.Audio && preset.CarriesAudio)
                {
                    tracks = AudioCapture.Prepare(_gameData.Level, _registry, timeline, levelFps, _session.Seed,
                        out var hasDsp);
                    LastHadDspEffects = hasDsp;
                }

                // In parallel it starts before the first counted frame, so the frames never wait for
                // the sound; after the frames it shows as a timeline at 0 until then.
                var engineSound = tracks != null && tracks.Count > 0 && settings.EngineAudio && LastHadDspEffects;
                if (engineSound && !settings.SoundAfterFrames) sound = StartEngineSound(timeline, tempFolder);
                else if (engineSound) _sound = 0f;

                var capture = _capture;
                var activeEncoder = encoder;
                encoderThread = new Thread(() =>
                {
                    try
                    {
                        foreach (var (_, data) in capture.Frames.GetConsumingEnumerable())
                        {
                            if (Volatile.Read(ref encoderFailure) == null) activeEncoder.WriteFrame(data);
                            capture.Return(data);
                        }
                    }
                    catch (Exception e)
                    {
                        Volatile.Write(ref encoderFailure, e.Message);
                        BHLogger.LogException<VideoExportService>(e);
                        // Keep draining so the main thread's backpressure never waits on a dead consumer.
                        try
                        {
                            foreach (var (_, data) in capture.Frames.GetConsumingEnumerable()) capture.Return(data);
                        }
                        catch (Exception)
                        {
                            // The collection was disposed under us - the export is already ending.
                        }
                    }
                }) { IsBackground = true, Name = "BH Video Export Encoder" };
                encoderThread.Start();

                // Rendering is driven by PostLateTick; this only waits for it to arm the last frame.
                while (!_session.IsDone)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    if (token.IsCancellationRequested) return Cancelled();
                    var failure = _capture.Failure ?? Volatile.Read(ref encoderFailure);
                    if (failure != null) return Fail(failure);
                    TickSound(sound);
                }

                // Every armed frame must reach the encoder before the camera goes away.
                while (_capture.Delivered < timeline.FrameCount)
                {
                    _capture.Flush();
                    if (_capture.Delivered >= timeline.FrameCount) break;
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    if (token.IsCancellationRequested) return Cancelled();
                    var failure = _capture.Failure ?? Volatile.Read(ref encoderFailure);
                    if (failure != null) return Fail(failure);
                    TickSound(sound);
                }

                _capture.CompleteAdding();
                _capture.SetRendering(false);
                await UniTask.WaitUntil(() => !encoderThread.IsAlive, cancellationToken: token);
                var encoded = Volatile.Read(ref encoderFailure);
                if (encoded != null) return Fail(encoded);

                // After the frames: the level stays frozen on its last one, and only the sound plays.
                if (engineSound && settings.SoundAfterFrames) sound = StartEngineSound(timeline, tempFolder);

                // A render faster than real time - or a recording after the frames - waits here for
                // the sound to reach the range's end.
                string engineWav = null;
                if (sound != null)
                {
                    while (_levelPlayer.AudioClockRunning)
                    {
                        Report(VideoExportStage.RecordingSound, _frameCount, _frameCount);
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        if (token.IsCancellationRequested) return Cancelled();
                        TickSound(sound);
                    }

                    engineWav = await WriteEngineSoundAsync(sound, timeline, tempFolder, token);

                    // SILENCE IS NOT A RECORDING: a pass with nothing on the tap is the pass having
                    // failed, never the level's sound - the offline mix replaces it, and the author is
                    // told the effects are missing.
                    if (engineWav != null)
                    {
                        tracks = null;
                    }
                    else
                    {
                        _sound = VideoExportProgress.NoSound;
                        BHLogger.LogWarning<VideoExportService>("engine sound pass recorded nothing; mixing offline.");
                        _userLogger.WarnKey(EngineAudioFallbackKey);
                    }
                }

                // The editor is handed back now: what is left runs off the main thread. Encoding is
                // reported FIRST, so the window drops the preview before its texture is released.
                Report(VideoExportStage.Encoding, _frameCount, _frameCount);
                ReleaseEditor();

                var wav = engineWav;
                if (tracks != null)
                {
                    wav = Path.Combine(tempFolder, "audio-offline.wav");
                    var wavPath = wav;
                    await UniTask.RunOnThreadPool(() => WriteWav(wavPath, tracks, timeline, token),
                        cancellationToken: token);
                }

                var finishing = encoder;
                await UniTask.RunOnThreadPool(() => finishing.Finish(wav, stage => ReportFromPool(stage), token),
                    cancellationToken: token);
                await UniTask.SwitchToMainThread();

                finished = true;
                Report(VideoExportStage.Done, _frameCount, _frameCount);
                LastOutput = output;
                _userLogger.InfoKey(DoneKey, output);
                return true;
            }
            catch (OperationCanceledException)
            {
                return Cancelled();
            }
            catch (Exception e)
            {
                BHLogger.LogException<VideoExportService>(e);
                return Fail(e.Message);
            }
            finally
            {
                await UniTask.SwitchToMainThread();
                // The session mutes the level before the pass lets go of the tap - see StopAudio.
                ReleaseEditor();
                sound?.Dispose();
                if (!finished) encoder?.Abort();
                encoder?.Dispose();
                TryDeleteTemp(tempFolder);
                _cancel?.Dispose();
                _cancel = null;
                IsRunning = false;
            }
        }

        /// <summary> The file or folder the last successful export wrote. </summary>
        public string LastOutput { get; private set; }

        public void PostLateTick()
        {
            if (_session == null || _session.IsDone || _cancel == null) return;

            try
            {
                _session.Step(_levelPlayer.LevelFrameState, _cancel.Token);
                if (_session.Holding) return;
                Report(_session.InPreroll ? VideoExportStage.Preroll : VideoExportStage.Rendering, _session.Captured,
                    _frameCount);
            }
            catch (Exception e)
            {
                // Never into the player loop: the run sees the failure on its next poll.
                BHLogger.LogException<VideoExportService>(e);
                _cancel?.Cancel();
            }
        }

        public void Dispose()
        {
            _cancel?.Cancel();
            ReleaseEditor();
            _progress.Dispose();
        }

        private void ReleaseEditor()
        {
            var session = _session;
            _session = null;
            session?.Dispose();

            var capture = _capture;
            _capture = null;
            capture?.Dispose();
        }

        private void ResolveRange(in VideoExportSettings settings, out int startFrame, out int endBoundary)
        {
            var wholeEnd = FrameRules.EndBoundaryOf(_gameData.Level.Settings.FrameDuration);
            startFrame = FrameRules.MinFrame;
            endBoundary = wholeEnd;

            switch (settings.Range)
            {
                case VideoExportRange.LoopRange when _playData.loopEndFrame > _playData.loopStartFrame:
                    startFrame = Math.Max(FrameRules.MinFrame, _playData.loopStartFrame);
                    endBoundary = Math.Min(wholeEnd, _playData.loopEndFrame);
                    break;
                case VideoExportRange.Custom:
                    startFrame = Math.Max(FrameRules.MinFrame, settings.StartFrame);
                    endBoundary = Math.Min(wholeEnd, settings.EndBoundary);
                    break;
            }

            if (endBoundary <= startFrame)
            {
                startFrame = FrameRules.MinFrame;
                endBoundary = wholeEnd;
            }
        }

        // The seed the export would render with, held only for as long as the envelopes take: a random
        // volume or pan rolls off it exactly as it does in a rendered export.
        private System.Collections.Generic.List<MixTrack> PrepareSoundOnly(in VideoExportSettings settings,
            VideoExportTimeline timeline, int levelFps)
        {
            var previous = _player.CurrentSeed;
            var applied = settings.Seed != LevelRules.NullSeed;
            var seed = applied ? _player.ApplySeed(settings.Seed) : previous;
            try
            {
                var tracks = AudioCapture.Prepare(_gameData.Level, _registry, timeline, levelFps, seed, out var hasDsp);
                LastHadDspEffects = hasDsp;
                return tracks;
            }
            finally
            {
                if (applied) _player.RestoreSeed(previous);
            }
        }

        private static void WriteWav(string path, System.Collections.Generic.List<MixTrack> tracks,
            VideoExportTimeline timeline, CancellationToken token)
        {
            using var writer = new WavWriter();
            writer.Open(path, AudioCapture.SampleRate, OfflineAudioMixer.OutputChannels);
            OfflineAudioMixer.Render(tracks, timeline.StartTime, timeline.EndTime, AudioCapture.SampleRate,
                timeline.OutFps, (buffer, count) => writer.Write(buffer, 0, count), () => token.IsCancellationRequested);
            token.ThrowIfCancellationRequested();
        }

        private string RecordingsRoot => PathUtils.GetRecordingsDirectoryInfo().FullName;
        private Guid LevelGuid => _gameData.MetaInfo.Meta.LevelId.value;
        private string LevelName => _localization.Resolve(_gameData.MetaInfo.Meta.LevelName);

        private bool Fail(string error)
        {
            Report(VideoExportStage.Failed, 0, _frameCount, error);
            _userLogger.ErrorKey(FailedKey, error);
            return false;
        }

        private bool Cancelled()
        {
            Report(VideoExportStage.Cancelled, 0, _frameCount);
            return false;
        }

        private void ReportFromPool(VideoExportStage stage) =>
            UniTask.Post(() => Report(stage, _frameCount, _frameCount));

        private void Report(VideoExportStage stage, int frame, int count, string error = null)
        {
            var elapsed = _clock?.Elapsed.TotalSeconds ?? 0d;
            _progress.OnNext(new VideoExportProgress(stage, frame, count, elapsed, error, _sound));
        }

        // The sound on the audio clock, from the pre-roll's start; see EngineAudioPass. Null when the
        // scene has no listener to tap - the offline mix takes over, and the author is told.
        private EngineAudioPass StartEngineSound(VideoExportTimeline timeline, string tempFolder)
        {
            var pass = new EngineAudioPass(Path.Combine(tempFolder, "engine-sound.raw"));
            if (!pass.Begin())
            {
                pass.Dispose();
                _sound = VideoExportProgress.NoSound;
                BHLogger.LogWarning<VideoExportService>("No AudioListener for the sound pass; mixing offline.");
                _userLogger.WarnKey(EngineAudioFallbackKey);
                return null;
            }

            _soundFrom = timeline.StartTime - timeline.PrerollTime;
            _soundEnd = timeline.EndTime + SoundPassTail;
            _sound = 0f;
            var dsp = _session.StartAudio(_soundFrom);
            pass.Arm(_soundFrom, dsp);
            return pass;
        }

        // Once per engine frame: the tap drained, the second timeline moved, and the sound stopped
        // once it is past the range.
        private void TickSound(EngineAudioPass sound)
        {
            if (sound == null || !_levelPlayer.AudioClockRunning) return;
            sound.Drain();
            var time = _session.AudioTime;
            _sound = Mathf.Clamp01((float)((time - _soundFrom) / (_soundEnd - _soundFrom)));
            if (time < _soundEnd) return;

            _sound = 1f;
            _session.StopAudio();
            sound.Stop();
        }

        // The recorded range written out as a WAV. Null when it holds nothing.
        private static async UniTask<string> WriteEngineSoundAsync(EngineAudioPass sound, VideoExportTimeline timeline,
            string tempFolder, CancellationToken token)
        {
            var wav = Path.Combine(tempFolder, "audio.wav");
            var recorded = await UniTask.RunOnThreadPool(() => sound.WriteRange(wav, timeline.StartTime, timeline.EndTime),
                cancellationToken: token);
            await UniTask.SwitchToMainThread();
            BHLogger.Log<VideoExportService>("engine sound pass: " + sound.Report);
            return recorded ? wav : null;
        }

        // The warm bot's bake, reported as the Baking stage and handed a frame back between slices so
        // the window keeps drawing and Stop keeps answering. Same shape as Services.Game's
        // LoadingBotPrebakeHost, drawn into this window instead of the loading screen.
        private sealed class BakeHost : IBotPrebakeHost
        {
            private readonly VideoExportService _owner;

            public BakeHost(VideoExportService owner) => _owner = owner;

            public double FrameBudgetMs => BakeSliceMs;

            public void ReportProgress(float normalized) =>
                _owner.Report(VideoExportStage.Baking, (int)(Mathf.Clamp01(normalized) * BakeSteps), BakeSteps);

            public UniTask YieldFrame(CancellationToken token) => UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        private static void TryDeleteTemp(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return;
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                var root = Path.GetDirectoryName(folder);
                if (!string.IsNullOrEmpty(root) && Directory.Exists(root) &&
                    Directory.GetFileSystemEntries(root).Length == 0)
                    Directory.Delete(root);
            }
            catch (Exception e)
            {
                BHLogger.LogWarning<VideoExportService>("Temp folder left behind: " + e.Message);
            }
        }
    }
}
