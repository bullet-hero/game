using System;
using System.IO;
using System.Text;

namespace BH.Services.GameEditor.VideoExport.Audio
{
    /// <summary> Writes a 32-bit float RIFF/WAVE file (format tag 3) as samples arrive, patching the
    /// size fields on <see cref="Close"/>. Pure System.IO. </summary>
    public sealed class WavWriter : IDisposable
    {
        private const short FormatIeeeFloat = 3;
        private const short BitsPerSample = 32;
        private const int RiffSizeOffset = 4;
        private const int FactSamplesOffset = 46;
        private const int DataSizeOffset = 54;
        private const int HeaderSize = 58;

        private FileStream _stream;
        private BinaryWriter _writer;
        private int _channels;
        private long _samples;

        public int SampleRate { get; private set; }

        /// <summary> Sample frames written so far (one per channel group). </summary>
        public long SampleFrames => _channels == 0 ? 0 : _samples / _channels;

        /// <summary> Creates <paramref name="path"/> and writes a header with zero sizes. </summary>
        public void Open(string path, int sampleRate, int channels)
        {
            if (_stream != null) throw new InvalidOperationException("Already open.");
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            if (channels <= 0) throw new ArgumentOutOfRangeException(nameof(channels));

            SampleRate = sampleRate;
            _channels = channels;
            _samples = 0;
            _stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 1 << 16);
            _writer = new BinaryWriter(_stream, Encoding.ASCII, true);

            var blockAlign = (short)(channels * BitsPerSample / 8);
            _writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            _writer.Write(0);
            _writer.Write(Encoding.ASCII.GetBytes("WAVE"));

            // A non-PCM format carries cbSize (18-byte fmt) and a fact chunk, per the WAVE spec.
            _writer.Write(Encoding.ASCII.GetBytes("fmt "));
            _writer.Write(18);
            _writer.Write(FormatIeeeFloat);
            _writer.Write((short)channels);
            _writer.Write(sampleRate);
            _writer.Write(sampleRate * blockAlign);
            _writer.Write(blockAlign);
            _writer.Write(BitsPerSample);
            _writer.Write((short)0);

            _writer.Write(Encoding.ASCII.GetBytes("fact"));
            _writer.Write(4);
            _writer.Write(0);

            _writer.Write(Encoding.ASCII.GetBytes("data"));
            _writer.Write(0);
        }

        /// <summary> Appends interleaved samples; the count must be a whole number of frames. </summary>
        public void Write(float[] interleaved, int offset, int count)
        {
            if (_writer == null) throw new InvalidOperationException("Not open.");
            if (count % _channels != 0) throw new ArgumentException("Not a whole number of frames.", nameof(count));

            for (var i = 0; i < count; i++) _writer.Write(interleaved[offset + i]);
            _samples += count;
        }

        /// <summary> Drops every sample frame past <paramref name="frames"/>; nothing when there are
        /// fewer. </summary>
        public void Truncate(long frames)
        {
            if (_writer == null) throw new InvalidOperationException("Not open.");
            if (frames < 0 || frames >= SampleFrames) return;

            _writer.Flush();
            _samples = frames * _channels;
            _stream.SetLength(HeaderSize + _samples * (BitsPerSample / 8));
            _stream.Position = _stream.Length;
        }

        /// <summary> Patches the RIFF, fact and data sizes and closes the file. </summary>
        public void Close()
        {
            if (_writer == null) return;

            var dataBytes = _samples * (BitsPerSample / 8);
            _writer.Flush();
            _stream.Position = RiffSizeOffset;
            _writer.Write((int)(HeaderSize - 8 + dataBytes));
            _stream.Position = FactSamplesOffset;
            _writer.Write((int)SampleFrames);
            _stream.Position = DataSizeOffset;
            _writer.Write((int)dataBytes);
            _writer.Flush();

            _writer.Dispose();
            _stream.Dispose();
            _writer = null;
            _stream = null;
        }

        public void Dispose() => Close();
    }
}