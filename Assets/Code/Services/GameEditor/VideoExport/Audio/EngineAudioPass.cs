using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.Services.GameEditor.VideoExport.Audio
{
    // THE SOUND WITH EFFECTS, RECORDED IN REAL TIME. A track's effects run in Unity's AudioMixer
    // (FMOD DSP), which pure C# cannot reproduce, and AudioRenderer - the offline capture Unity
    // Recorder uses - gave no samples at all in an IL2CPP player (2026-10-03: GetSampleCountForCaptureFrame
    // was 0 on 11237 of 11237 frames). So after the frames, the level plays once more at real speed
    // and ListenerTap copies the listener's final mix, keeping the speakers silent.
    //
    // ALIGNMENT IS BY THE AUDIO CLOCK. Each main-thread frame pairs the level time with
    // AudioSettings.dspTime; both advance in real time, so their difference is one constant (its
    // median is taken against frame jitter), and level time t is DSP time t - offset. The tap knows the
    // DSP time of its first sample, which turns that into a sample index. The output latency of a
    // source starting is not corrected - measured at under one 60 fps frame is the expectation, and
    // the author's build is the measurement (the log line carries the offset).
    //
    // NOT PARALLEL WITH THE FRAMES, on purpose: the mixer runs at the speed of the audio device, the
    // frames at the speed of the GPU, and any frame slower than real time would have the audio run
    // ahead of the level - AudioProvider would reseek the sources and the hitch would be in the video.

    /// <summary> One real-time recording of the engine's output, cut to a level-time range. </summary>
    public sealed class EngineAudioPass : IDisposable
    {
        private readonly string _rawPath;
        private readonly List<double> _offsets = new();
        private ListenerTap _tap;
        private FileStream _raw;
        private BinaryWriter _rawWriter;
        private long _rawSamples;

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

        public void Arm() => _tap.Arm();

        /// <summary> Records this frame's (level time, DSP time) pair and drains the tap. Main thread. </summary>
        public void Tick(double levelTime)
        {
            _offsets.Add(levelTime - AudioSettings.dspTime);
            Drain();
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
            if (Channels <= 0 || _rawSamples == 0 || firstDsp < 0d || _offsets.Count == 0)
            {
                Report = $"nothing recorded (samples {_rawSamples}, channels {Channels})";
                return false;
            }

            _offsets.Sort();
            var offset = _offsets[_offsets.Count / 2];

            // Level time t is DSP time t - offset; the first recorded frame is at firstDsp.
            var startFrame = (long)Math.Round((t0 - offset - firstDsp) * SampleRate);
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
                     $"offset {offset:0.0000} s over {_offsets.Count} frames, start {startFrame} frames, peak {peak:0.0000}";
            return peak > 0f;
        }

        public void Dispose()
        {
            if (_tap != null) Object.Destroy(_tap);
            _rawWriter?.Dispose();
            _raw?.Dispose();
            _rawWriter = null;
            _raw = null;
        }

        private void Drain()
        {
            while (_tap.TryDequeue(out var chunk))
            {
                for (var i = 0; i < chunk.Length; i++) _rawWriter.Write(chunk[i]);
                _rawSamples += chunk.Length;
            }
        }
    }
}
