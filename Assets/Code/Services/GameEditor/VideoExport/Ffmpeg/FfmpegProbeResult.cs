using System;
using System.Collections.Generic;
using BH.Services.GameEditor.VideoExport.Models;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    /// <summary> What the export window says about ffmpeg. </summary>
    public enum FfmpegStatus : byte
    {
        /// <summary> The probe has not finished yet. </summary>
        Checking = 0,

        /// <summary> This platform cannot start a process at all (mobile). </summary>
        Unsupported = 1,

        /// <summary> No candidate path exists - or the manual path does not. </summary>
        NotFound = 2,

        /// <summary> Found, but it would not run, did not answer as ffmpeg, or no encoder works. </summary>
        Failed = 3,

        /// <summary> Runs, and is older than <see cref="FfmpegRules.MinMajor"/>. </summary>
        TooOld = 4,

        /// <summary> Usable: supported version and at least one working preset. </summary>
        Ok = 5,
    }

    /// <summary> One finished probe. Immutable; a new probe makes a new one. </summary>
    public sealed class FfmpegProbeResult
    {
        public static readonly FfmpegProbeResult Checking = new(FfmpegStatus.Checking);

        public FfmpegProbeResult(FfmpegStatus status, string path = null, FfmpegVersion version = default,
            IReadOnlyList<VideoPreset> presets = null, IReadOnlyList<string> searched = null, string errorText = null,
            bool isManual = false)
        {
            Status = status;
            Path = path;
            Version = version;
            Presets = presets ?? Array.Empty<VideoPreset>();
            Searched = searched ?? Array.Empty<string>();
            ErrorText = errorText;
            IsManual = isManual;
        }

        public FfmpegStatus Status { get; }

        /// <summary> The executable used, or the manual path that failed. </summary>
        public string Path { get; }

        public FfmpegVersion Version { get; }
        public IReadOnlyList<VideoPreset> Presets { get; }

        /// <summary> Every path looked at, for the NotFound message. </summary>
        public IReadOnlyList<string> Searched { get; }

        public string ErrorText { get; }

        /// <summary> Whether <see cref="Path"/> came from the author's own choice. </summary>
        public bool IsManual { get; }

        public bool IsOk => Status == FfmpegStatus.Ok;

        /// <summary> The preset with this id, or default when this ffmpeg cannot make it. </summary>
        public VideoPreset FindPreset(string id)
        {
            foreach (var preset in Presets)
                if (preset.Id == id)
                    return preset;
            return default;
        }
    }

    /// <summary> The <c>ffmpeg</c> section of <c>local.json</c>. </summary>
    public sealed class FfmpegLocalSettings
    {
        /// <summary> The author's own ffmpeg; empty means search for one. </summary>
        public string Path;
    }
}
