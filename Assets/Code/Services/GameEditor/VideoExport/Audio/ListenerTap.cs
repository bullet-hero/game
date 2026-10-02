using System;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;

namespace BH.Services.GameEditor.VideoExport.Audio
{
    // OnAudioFilterRead on the AudioListener's own GameObject receives the FINAL mix - every source
    // after its mixer group, effects included - on the audio thread, just before it goes to the
    // device. Copying it out and then clearing the buffer is both the recording and the silence.

    /// <summary> Copies the listener's output while armed, and silences the speakers while it lives. </summary>
    public sealed class ListenerTap : MonoBehaviour
    {
        private readonly ConcurrentQueue<float[]> _chunks = new();
        private volatile bool _armed;
        private int _channels;
        private long _firstDspBits = BitConverter.DoubleToInt64Bits(-1d);

        /// <summary> Channels of the output, known after the first callback; 0 before. </summary>
        public int Channels => Volatile.Read(ref _channels);

        /// <summary> DSP time at the start of the first recorded buffer; negative before it. </summary>
        public double FirstDspTime => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _firstDspBits));

        public void Arm() => _armed = true;
        public void Disarm() => _armed = false;

        public bool TryDequeue(out float[] chunk) => _chunks.TryDequeue(out chunk);

        private void OnAudioFilterRead(float[] data, int channels)
        {
            Volatile.Write(ref _channels, channels);

            if (_armed)
            {
                if (FirstDspTime < 0d)
                    Interlocked.Exchange(ref _firstDspBits, BitConverter.DoubleToInt64Bits(AudioSettings.dspTime));
                var copy = new float[data.Length];
                Array.Copy(data, copy, data.Length);
                _chunks.Enqueue(copy);
            }

            Array.Clear(data, 0, data.Length);
        }
    }
}
