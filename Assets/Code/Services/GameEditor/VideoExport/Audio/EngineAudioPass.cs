using System;
using System.IO;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.Services.GameEditor.VideoExport.Audio
{
    // THE SOUND WITH EFFECTS, RECORDED IN REAL TIME, WHILE THE FRAMES RENDER. A track's effects run in
    // Unity's AudioMixer (FMOD DSP), which pure C# cannot reproduce, and AudioRenderer - the offline
    // capture Unity Recorder uses - gave no samples at all in an IL2CPP player (2026-10-03:
    // GetSampleCountForCaptureFrame was 0 on 11237 of 11237 frames). So the level's sound plays at
    // real speed on GamePlayer's audio clock (LevelPlayer.StartAudioClock) - a second timeline that
    // only the sound follows - while the frames step at the speed of the GPU, and ListenerTap copies
    // the listener's final mix, keeping the speakers silent.
    //
    // ALIGNMENT IS BY CONSTRUCTION. The clock pins a level time to a DSP time when it starts, and the
    // sound follows dspTime from there, so level time t is DSP time t - offset with one exact offset.
    // The tap knows the DSP time of its first sample, which turns that into a sample index. The output
    // latency of a source starting is not corrected - the log line carries the start, and the
    // sequential pass this replaced measured it at 17 ms (2026-10-03).
    //
    // A sequential pass (the level played again after the frames) was the first version: it worked,
    // and cost the range's whole length on top of the render. It is gone because the clock needs no
    // second playthrough, not because it was wrong.

    /// <summary> One real-time recording of the engine's output, cut to a level-time range. </summary>
    public sealed class EngineAudioPass : IDisposable
    {
        /// <summary> Frames the tap stays on after the pass is disposed, so the mute that precedes it
        /// reaches the sources before the speakers are handed back. </summary>
        private const int TapReleaseFrames = 3;

        private readonly string _rawPath;
        private ListenerTap _tap;
        private FileStream _raw;
        private BinaryWriter _rawWriter;
        private long _rawSamples;
        private double _offset = double.NaN;

        public EngineAudioPass(string rawPath) => _rawPath = rawPath;

        public int SampleRate { get; private set; }
        public int Channels { get; private set; }

        /// <summary> One line for the log. </summary>
        public string Report { get; private set; } = "not run";

        /// <summary> Attaches the tap to the scene's listener; it silences the output from now on.
        /// False when there is no listener. Main thread. </summary>
        public bool Begin()
        {
            var listener = Object.FindAnyObjectByType<AudioListener>();
            if (listener == null) return false;

            SampleRate = AudioSettings.outputSampleRate;
            _tap = listener.gameObject.AddComponent<ListenerTap>();
            _raw = new FileStream(_rawPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16);
            _rawWriter = new BinaryWriter(_raw);
            return true;
        }

        /// <summary> Starts recording; <paramref name="levelTime"/> plays at <paramref name="dspTime"/>
        /// (what LevelPlayer.StartAudioClock pinned). Main thread. </summary>
        public void Arm(double levelTime, double dspTime)
        {
            _offset = levelTime - dspTime;
            _tap.Arm();
        }

        /// <summary> Moves what the tap holds to disk. Main thread, as often as convenient. </summary>
        public void Drain()
        {
            if (_tap == null || _rawWriter == null) return;
            while (_tap.TryDequeue(out var chunk))
            {
                for (var i = 0; i < chunk.Length; i++) _rawWriter.Write(chunk[i]);
                _rawSamples += chunk.Length;
            }
        }

        /// <summary> Stops recording and drains what is left. Main thread. </summary>
        public void Stop()
        {
            _tap.Disarm();
            Drain();
            Channels = _tap.Channels;
            _rawWriter.Flush();
        }

        /// <summary> Writes level time [<paramref name="t0"/>, <paramref name="t1"/>) as a float WAV.
        /// Silence where the recording has nothing. Any thread. False when nothing was recorded. </summary>
        public bool WriteRange(string wavPath, double t0, double t1)
        {
            var firstDsp = _tap != null ? _tap.FirstDspTime : -1d;
            if (Channels <= 0 || _rawSamples == 0 || firstDsp < 0d || double.IsNaN(_offset))
            {
                Report = $"nothing recorded (samples {_rawSamples}, channels {Channels})";
                return false;
            }

            // Level time t is DSP time t - offset; the first recorded frame is at firstDsp.
            var startFrame = (long)Math.Round((t0 - _offset - firstDsp) * SampleRate);
            var frames = (long)Math.Round((t1 - t0) * SampleRate);
            var recordedFrames = _rawSamples / Channels;

            var peak = 0f;
            using (var writer = new WavWriter())
            {
                writer.Open(wavPath, SampleRate, Channels);
                const int block = 4096;
                var buffer = new float[block * Channels];
                var bytes = new byte[buffer.Length * 4];

                for (long done = 0; done < frames; done += block)
                {
                    var count = (int)Math.Min(block, frames - done);
                    Array.Clear(buffer, 0, count * Channels);

                    var from = startFrame + done;
                    var lo = Math.Max(from, 0L);
                    var hi = Math.Min(from + count, recordedFrames);
                    if (hi > lo)
                    {
                        _raw.Position = lo * Channels * 4L;
                        var n = (int)(hi - lo) * Channels;
                        var read = _raw.Read(bytes, 0, n * 4);
                        Buffer.BlockCopy(bytes, 0, buffer, (int)(lo - from) * Channels * 4, read);
                    }

                    for (var i = 0; i < count * Channels; i++)
                    {
                        var v = Math.Abs(buffer[i]);
                        if (v > peak) peak = v;
                    }

                    writer.Write(buffer, 0, count * Channels);
                }
            }

            Report = $"rate {SampleRate} Hz x{Channels}, recorded {recordedFrames / (double)SampleRate:0.00} s, " +
                     $"offset {_offset:0.0000} s, start {startFrame} frames, peak {peak:0.0000}";
            return peak > 0f;
        }

        /// <summary> Closes the files now; the tap goes a few frames later, see
        /// <see cref="TapReleaseFrames"/>. Main thread. </summary>
        public void Dispose()
        {
            _rawWriter?.Dispose();
            _raw?.Dispose();
            _rawWriter = null;
            _raw = null;

            var tap = _tap;
            _tap = null;
            if (tap == null) return;
            tap.Disarm();
            UniTask.DelayFrame(TapReleaseFrames).ContinueWith(() =>
            {
                if (tap != null) Object.Destroy(tap);
            }).Forget();
        }
    }
}