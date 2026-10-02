using System;
using System.IO;
using System.Threading;
using BH.Services.GameEditor.VideoExport.Models;
using BH.Services.GameEditor.VideoExport.Native;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    // TWO PASSES for a video with sound: pass 1 pipes the raw frames into a video-only file in the
    // job's temp folder, pass 2 muxes that with the WAV into the real output, copying the video. A
    // sequence has one pass, straight into its folder, and the WAV is copied beside the frames. An
    // animation has no sound: WebP and APNG are encoded into the temp folder and moved, a GIF takes
    // two more passes there (palette, then the palette applied). A sound-only export starts nothing
    // in Begin and converts the WAV in Finish.
    //
    // NOTHING HALF-WRITTEN IS LEFT BEHIND. The video goes to the temp folder first and only a
    // finished mux (or a rename) puts a file at the output path; Abort kills whatever runs and deletes
    // what this encoder created. A sequence folder is the exception that cannot be staged - it is the
    // output - so Abort deletes it whole, which is safe because Begin created it fresh.

    /// <summary> One ffmpeg encode: frames in on the encoder thread, a finished file or folder out. </summary>
    public sealed class FfmpegEncoder : IDisposable
    {
        private readonly string _exe;
        private readonly VideoExportJob _job;
        private readonly string _tempVideo;
        private readonly string _pass1Log;
        private readonly string _pass2Log;

        private NativeProcess _pass1;
        private Stream _stdin;
        private bool _createdOutput;

        public FfmpegEncoder(string exe, VideoExportJob job)
        {
            _exe = exe;
            _job = job;
            _tempVideo = job.Preset.IsSequence || job.Preset.IsAudioOnly
                ? null
                : Path.Combine(job.TempFolder, "video." + (IsGif ? "mkv" : job.Preset.Extension));
            _pass1Log = Path.Combine(job.TempFolder, "ffmpeg-pass1.log");
            _pass2Log = Path.Combine(job.TempFolder, "ffmpeg-pass2.log");
        }

        private bool IsGif => _job.Preset.Kind == VideoPresetKind.Animated && _job.Preset.Encoder == "gif";

        /// <summary> Starts pass 1. Throws <see cref="FfmpegProcessException"/> when it cannot. </summary>
        public void Begin()
        {
            Directory.CreateDirectory(_job.TempFolder);

            if (_job.Preset.IsAudioOnly)
            {
                var folder = Path.GetDirectoryName(_job.OutputPath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                return;
            }

            string target;
            if (_job.Preset.IsSequence)
            {
                if (Directory.Exists(_job.OutputPath) && Directory.GetFileSystemEntries(_job.OutputPath).Length > 0)
                    throw new FfmpegProcessException("The folder already holds files: " + _job.OutputPath);
                Directory.CreateDirectory(_job.OutputPath);
                _createdOutput = true;
                target = _job.OutputPath;
            }
            else
            {
                var directory = Path.GetDirectoryName(_job.OutputPath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                target = _tempVideo;
            }

            try
            {
                _pass1 = NativeProcess.Start(_exe, FfmpegArguments.BuildVideoPass(_job, target), true, null, _pass1Log);
                _stdin = _pass1.StandardInput;
            }
            catch (Exception e)
            {
                throw new FfmpegProcessException("Could not start ffmpeg: " + e.Message, e);
            }
        }

        /// <summary> Writes one bottom-up RGBA frame. Encoder thread. Throws
        /// <see cref="FfmpegProcessException"/> with ffmpeg's own words when it has exited. </summary>
        public void WriteFrame(byte[] rgba)
        {
            try
            {
                _stdin.Write(rgba, 0, rgba.Length);
            }
            catch (IOException e)
            {
                throw new FfmpegProcessException(Explain("ffmpeg stopped reading frames", _pass1Log, e.Message), e);
            }
        }

        /// <summary> Ends the input, waits for pass 1, and muxes (or moves) the result into place.
        /// Blocking; any thread but the main one. </summary>
        public void Finish(string wavPathOrNull, Action<VideoExportStage> stage, CancellationToken token)
        {
            stage?.Invoke(VideoExportStage.Encoding);

            if (_job.Preset.IsAudioOnly)
            {
                if (wavPathOrNull == null) throw new FfmpegProcessException("The level has no sound to export.");
                var staged = Path.Combine(_job.TempFolder, "sound." + _job.Preset.Extension);
                RunPass(FfmpegArguments.BuildAudioPass(wavPathOrNull, Staged(_job, staged)), _pass2Log, "audio", token);
                MoveIntoPlace(staged, _job.OutputPath);
                return;
            }

            CloseInput();

            while (!_pass1.WaitForExit(500))
            {
                if (!token.IsCancellationRequested) continue;
                FfmpegProcess.KillQuietly(_pass1);
                throw new FfmpegProcessException("Cancelled.");
            }

            if (_pass1.ExitCode != 0)
                throw new FfmpegProcessException(Explain($"ffmpeg exited with {_pass1.ExitCode}", _pass1Log, null));

            if (_job.Preset.IsSequence)
            {
                if (wavPathOrNull != null)
                    File.Copy(wavPathOrNull, Path.Combine(_job.OutputPath, FfmpegArguments.SequenceAudioFileName), true);
                return;
            }

            if (IsGif)
            {
                var palette = Path.Combine(_job.TempFolder, "palette.png");
                var gif = Path.Combine(_job.TempFolder, "video.gif");
                RunPass(FfmpegArguments.BuildPalettePass(_tempVideo, palette), _pass2Log, "palette", token);
                RunPass(FfmpegArguments.BuildPaletteUsePass(_tempVideo, palette, gif), _pass2Log, "gif", token);
                MoveIntoPlace(gif, _job.OutputPath);
                return;
            }

            if (_job.Preset.Kind == VideoPresetKind.Animated)
            {
                MoveIntoPlace(_tempVideo, _job.OutputPath);
                return;
            }

            if (wavPathOrNull == null)
            {
                MoveIntoPlace(_tempVideo, _job.OutputPath);
                return;
            }

            stage?.Invoke(VideoExportStage.Muxing);
            _createdOutput = true;
            var code = FfmpegProcess.Run(_exe, FfmpegArguments.BuildMuxPass(_tempVideo, wavPathOrNull, _job), null,
                _pass2Log, -1, token);
            if (code != 0) throw new FfmpegProcessException(Explain($"ffmpeg (mux) exited with {code}", _pass2Log, null));
        }

        /// <summary> Kills whatever runs and deletes what this encoder created. Any thread; never throws. </summary>
        public void Abort()
        {
            CloseInput();
            FfmpegProcess.KillQuietly(_pass1);
            if (!_createdOutput) return;

            try
            {
                if (_job.Preset.IsSequence)
                {
                    if (Directory.Exists(_job.OutputPath)) Directory.Delete(_job.OutputPath, true);
                }
                else if (File.Exists(_job.OutputPath))
                {
                    File.Delete(_job.OutputPath);
                }
            }
            catch (Exception)
            {
                // A file still held by a process that outlived its kill - nothing more to do here.
            }
        }

        public void Dispose()
        {
            CloseInput();
            _pass1?.Dispose();
            _pass1 = null;
        }

        private void CloseInput()
        {
            try
            {
                _stdin?.Dispose();
            }
            catch (Exception)
            {
                // The child is already gone; its exit code says why.
            }

            _stdin = null;
        }

        private void RunPass(System.Collections.Generic.List<string> args, string log, string what,
            CancellationToken token)
        {
            var code = FfmpegProcess.Run(_exe, args, null, log, -1, token);
            if (code != 0) throw new FfmpegProcessException(Explain($"ffmpeg ({what}) exited with {code}", log, null));
        }

        // The same job pointed at a file in the temp folder, so a pass never writes the real output.
        private static VideoExportJob Staged(in VideoExportJob job, string path) =>
            new(job.Settings, job.Preset, path, job.TempFolder, job.FrameCount);

        private void MoveIntoPlace(string from, string to)
        {
            _createdOutput = true;
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        }

        private static string Explain(string what, string log, string detail)
        {
            var tail = FfmpegProcess.Tail(log, FfmpegRules.ErrorTailLines);
            if (tail.Length > 0) return what + ":\n" + tail;
            return string.IsNullOrEmpty(detail) ? what + "." : what + ": " + detail;
        }
    }
}
