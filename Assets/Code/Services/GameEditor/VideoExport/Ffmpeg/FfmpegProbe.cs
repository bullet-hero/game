using System;
using System.Collections.Generic;
using System.IO;
using BH.Services.Shared.Storage;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    // One probe per app SESSION, so the result is STATIC while the service is an editor-scope singleton.
    // Refresh is "Check again"; the manual path refreshes too. FfmpegProbeRunner (Unity-free) probes; this
    // owns the cache, the local.json path, the main-thread inputs and the event.

    /// <summary> The editor's view of ffmpeg: cached probe result, manual path, change event. </summary>
    public sealed class FfmpegProbe : IDisposable
    {
        public const string LocalSection = "ffmpeg";

        private static FfmpegProbeResult _cached;

        private readonly LocalSettingsService _local;
        private readonly Subject<FfmpegProbeResult> _changed = new();

        // A completion source, not Preserve(): a preserved task memoizes only after it completes, so a
        // second caller joining a probe in flight throws "Already continuation registered".

        private UniTaskCompletionSource<FfmpegProbeResult> _running;

        public FfmpegProbe(LocalSettingsService local) => _local = local;

        /// <summary> The last finished probe, or <see cref="FfmpegProbeResult.Checking"/>. </summary>
        public FfmpegProbeResult Current => _cached ?? FfmpegProbeResult.Checking;

        /// <summary> Raised on the main thread whenever <see cref="Current"/> changes. </summary>
        public IObservable<FfmpegProbeResult> Changed => _changed;

        /// <summary> The author's own ffmpeg path, empty when searching. </summary>
        public string ManualPath => _local.Get<FfmpegLocalSettings>(LocalSection, null)?.Path ?? string.Empty;

        /// <summary> The cached result, probing first when there is none. </summary>
        public UniTask<FfmpegProbeResult> EnsureAsync() =>
            _cached != null ? UniTask.FromResult(_cached) : RefreshAsync();

        /// <summary> Stores (or clears, with null/empty) the manual path and probes again. </summary>
        public UniTask<FfmpegProbeResult> SetManualPathAsync(string path)
        {
            _local.Set(LocalSection, new FfmpegLocalSettings { Path = path?.Trim() ?? string.Empty });
            return RefreshAsync();
        }

        /// <summary> Probes again. A probe already running is joined rather than doubled. </summary>
        public UniTask<FfmpegProbeResult> RefreshAsync()
        {
            if (_running != null) return _running.Task;

            _cached = null;
            _changed.OnNext(FfmpegProbeResult.Checking);
            var running = _running = new UniTaskCompletionSource<FfmpegProbeResult>();
            RunOnPoolAsync(CaptureInputs(), running).Forget();
            return running.Task;
        }

        public void Dispose() => _changed.Dispose();

        private async UniTaskVoid RunOnPoolAsync(FfmpegProbeRunner.Inputs inputs,
            UniTaskCompletionSource<FfmpegProbeResult> running)
        {
            FfmpegProbeResult result;
            try
            {
                result = await UniTask.RunOnThreadPool(() => FfmpegProbeRunner.Run(inputs));
            }
            catch (Exception e)
            {
                BHLogger.LogException<FfmpegProbe>(e);
                result = new FfmpegProbeResult(FfmpegStatus.Failed, errorText: e.Message);
            }

            // Subscribers are views; whichever path got here, they hear it on the main thread.
            await UniTask.SwitchToMainThread();
            _cached = result;
            _running = null;
            try
            {
                Log(result);
                _changed.OnNext(result);
            }
            finally
            {
                running.TrySetResult(result);
            }
        }

        private FfmpegProbeRunner.Inputs CaptureInputs() => new(
            CurrentOs,
            ManualPath,
            Environment.GetEnvironmentVariable(FfmpegRules.PathVariable),
            Path.Combine(Application.persistentDataPath, "tools"),
            Environment.GetEnvironmentVariable("PATH"),
            Path.Combine(Application.temporaryCachePath, "ffmpeg-probe"));

        private static FfmpegLocator.Os CurrentOs
        {
            get
            {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
                return FfmpegLocator.Os.MacOs;
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
                return FfmpegLocator.Os.Linux;
#else
                return FfmpegLocator.Os.Windows;
#endif
            }
        }

        private static void Log(FfmpegProbeResult result)
        {
            var presets = new List<string>();
            foreach (var preset in result.Presets) presets.Add(preset.Id + "=" + preset.Encoder);
            BHLogger.Log<FfmpegProbe>(
                $"ffmpeg {result.Status} path='{result.Path}' version='{result.Version.Raw}' " +
                $"presets=[{string.Join(", ", presets)}] {result.ErrorText}");
        }
    }
}