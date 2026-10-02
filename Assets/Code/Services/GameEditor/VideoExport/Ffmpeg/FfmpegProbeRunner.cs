using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Services.GameEditor.VideoExport.Native;
using BH.Shared.Logging;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    // EVERYTHING HERE ENDS IN A RESULT, NEVER IN AN EXCEPTION (the plan's error-handling amendment).
    // It runs on the thread pool; whatever goes wrong - a process that will not start, a file that
    // cannot be read, an IL2CPP marshalling surprise - is caught at the top of Run, logged, and
    // becomes Status = Failed with the message, which is what the window shows.
    //
    // A LISTED HARDWARE ENCODER IS NOT A WORKING ONE. `-encoders` lists what the build contains, so a
    // build with NVENC, AMF and QSV lists all three on a machine with one GPU. Every hardware candidate
    // a preset would reach is test-encoded (FfmpegArguments.BuildEncoderTest) before Resolve may pick
    // it; software encoders are trusted from the listing.
    //
    // No Unity API here - the main-thread-only values arrive in Inputs - so the whole probe runs, and
    // is checked, against a real ffmpeg outside the engine.

    /// <summary> The probe itself: locate, <c>-version</c>, <c>-encoders</c>, test-encode, resolve.
    /// Synchronous and blocking - call it off the main thread. </summary>
    public static class FfmpegProbeRunner
    {
        /// <summary> Everything the probe needs that only the main thread may read. </summary>
        public readonly struct Inputs
        {
            public Inputs(FfmpegLocator.Os os, string manualPath, string environmentPath, string toolsFolder,
                string pathVariable, string tempFolder)
            {
                Os = os;
                ManualPath = manualPath;
                EnvironmentPath = environmentPath;
                ToolsFolder = toolsFolder;
                PathVariable = pathVariable;
                TempFolder = tempFolder;
            }

            public FfmpegLocator.Os Os { get; }
            public string ManualPath { get; }
            public string EnvironmentPath { get; }
            public string ToolsFolder { get; }
            public string PathVariable { get; }

            /// <summary> Where the probe's own logs go; a fresh subfolder is made and removed per run. </summary>
            public string TempFolder { get; }
        }

        /// <summary> The whole probe. Never throws: every failure is a result. </summary>
        public static FfmpegProbeResult Run(Inputs inputs)
        {
            try
            {
                return RunUnguarded(inputs);
            }
            catch (Exception e)
            {
                BHLogger.LogException(e, null, nameof(FfmpegProbeRunner));
                return new FfmpegProbeResult(FfmpegStatus.Failed, errorText: e.Message);
            }
        }

        private static FfmpegProbeResult RunUnguarded(Inputs inputs)
        {
            if (!NativeProcess.IsSupported) return new FfmpegProbeResult(FfmpegStatus.Unsupported);

            var isManual = !string.IsNullOrWhiteSpace(inputs.ManualPath);
            var candidates = FfmpegLocator.Candidates(inputs.Os, inputs.ManualPath, inputs.EnvironmentPath,
                inputs.ToolsFolder, inputs.PathVariable, Environment.GetEnvironmentVariable);
            var exe = FfmpegLocator.FirstExisting(candidates);
            if (exe == null)
                return new FfmpegProbeResult(FfmpegStatus.NotFound, isManual ? inputs.ManualPath.Trim() : null,
                    searched: candidates, isManual: isManual);

            var folder = Path.Combine(inputs.TempFolder, Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                return Probe(exe, folder, candidates, isManual);
            }
            catch (Exception e)
            {
                BHLogger.LogException(e, null, nameof(FfmpegProbeRunner));
                return new FfmpegProbeResult(FfmpegStatus.Failed, exe, searched: candidates, errorText: e.Message,
                    isManual: isManual);
            }
            finally
            {
                TryDeleteFolder(folder);
            }
        }

        private static FfmpegProbeResult Probe(string exe, string folder, IReadOnlyList<string> searched, bool isManual)
        {
            FfmpegProbeResult Fail(string error, FfmpegVersion version = default) =>
                new(FfmpegStatus.Failed, exe, version, searched: searched, errorText: error, isManual: isManual);

            var versionOut = Path.Combine(folder, "version.out");
            var versionErr = Path.Combine(folder, "version.err");
            int code;
            try
            {
                code = FfmpegProcess.Run(exe, new[] { "-version" }, versionOut, versionErr, FfmpegRules.ProbeTimeoutMs,
                    CancellationToken.None);
            }
            catch (FfmpegProcessException e)
            {
                return Fail(e.Message);
            }

            if (code != 0) return Fail($"-version exited with {code}. {FfmpegProcess.Tail(versionErr, 3)}".Trim());

            var firstLine = FfmpegProcess.FirstLine(versionOut);
            if (!FfmpegVersion.TryParse(firstLine, out var version))
                return Fail("Not an ffmpeg version line: " + (firstLine ?? "<no output>"));

            if (!version.IsSupported)
                return new FfmpegProbeResult(FfmpegStatus.TooOld, exe, version, searched: searched, isManual: isManual);

            var encodersOut = Path.Combine(folder, "encoders.out");
            try
            {
                code = FfmpegProcess.Run(exe, new[] { "-hide_banner", "-encoders" }, encodersOut, null,
                    FfmpegRules.ProbeTimeoutMs, CancellationToken.None);
            }
            catch (FfmpegProcessException e)
            {
                return Fail(e.Message, version);
            }

            if (code != 0) return Fail($"-encoders exited with {code}.", version);

            var listed = FfmpegEncoderList.Parse(File.ReadAllText(encodersOut));
            var working = WorkingEncoders(exe, folder, listed);
            var presets = FfmpegArguments.Resolve(working);
            if (presets.Count == 0) return Fail("No encoder this game uses works with this ffmpeg.", version);

            return new FfmpegProbeResult(FfmpegStatus.Ok, exe, version, presets, searched, isManual: isManual);
        }

        /// <summary> Per preset, the first listed encoder that works: software as listed, hardware only
        /// after a test encode. Each hardware encoder is tested at most once. </summary>
        private static HashSet<string> WorkingEncoders(string exe, string folder, HashSet<string> listed)
        {
            var working = new HashSet<string>(StringComparer.Ordinal);
            var tested = new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (var definition in FfmpegArguments.Definitions)
            {
                foreach (var encoder in definition.Encoders)
                {
                    if (!listed.Contains(encoder)) continue;

                    if (!FfmpegArguments.IsHardware(encoder))
                    {
                        working.Add(encoder);
                        break;
                    }

                    if (!tested.TryGetValue(encoder, out var works))
                    {
                        works = TestEncode(exe, folder, encoder);
                        tested[encoder] = works;
                    }

                    if (!works) continue;
                    working.Add(encoder);
                    break;
                }

                // A format with sound also needs its audio encoder, which is software everywhere
                // (aac, flac, pcm_s16le, libopus) - without this MP4 vanished, since no format lists
                // aac among its encoders.
                var audio = FfmpegArguments.AudioEncoderOf(definition);
                if (audio != null && listed.Contains(audio)) working.Add(audio);
            }

            return working;
        }

        private static bool TestEncode(string exe, string folder, string encoder)
        {
            var log = Path.Combine(folder, "test-" + encoder + ".err");
            try
            {
                var code = FfmpegProcess.Run(exe, FfmpegArguments.BuildEncoderTest(encoder), null, log,
                    FfmpegRules.ProbeTimeoutMs, CancellationToken.None);
                if (code == 0) return true;

                BHLogger.Log($"{encoder} unavailable here (exit {code}): {FfmpegProcess.Tail(log, 2)}", null,
                    nameof(FfmpegProbeRunner));
                return false;
            }
            catch (FfmpegProcessException e)
            {
                BHLogger.Log($"{encoder} unavailable here: {e.Message}", null, nameof(FfmpegProbeRunner));
                return false;
            }
        }

        private static void TryDeleteFolder(string folder)
        {
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
            catch (Exception)
            {
                // A log still held by a child that outlived its kill; temporaryCachePath is the OS's to clear.
            }
        }
    }
}
