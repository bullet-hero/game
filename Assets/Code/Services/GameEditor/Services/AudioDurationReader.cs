using System;
using System.IO;
using BH.Shared.Logging;

namespace BH.Services.GameEditor.Services
{
    // Reads a song's length from its container header, never by decoding (async, and several MB for one
    // number). An .mp3 without a Xing/Info/VBRI header is walked frame by frame, 4 bytes read per frame.

    /// <summary> Reads a song's duration out of its container header. </summary>
    public static class AudioDurationReader
    {
        /// <summary> Duration in seconds, or 0 when the file is missing, unreadable, or in a format
        /// whose length cannot be had cheaply. Never throws - an unreadable song is a level that
        /// falls back, not an import that fails. </summary>
        public static float TryReadSeconds(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return 0f;

            try
            {
                var extension = Path.GetExtension(path).ToLowerInvariant();
                return extension switch
                {
                    ".ogg" => ReadOggSeconds(path),
                    ".wav" => ReadWavSeconds(path),
                    ".mp3" => ReadMp3Seconds(path),
                    _ => 0f,
                };
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<AudioDurationMarker>(
                    $"Could not read the duration of '{path}': {exception.Message}");
                return 0f;
            }
        }

        // The LAST Ogg page's granule position is the sample count; the rate is in the first page's Vorbis
        // header.
        // The last page is found by scanning a tail window backwards (a page is at most ~64 KB).
        private static float ReadOggSeconds(string path)
        {
            using var stream = File.OpenRead(path);
            if (stream.Length < HeaderProbeLength) return 0f;

            var sampleRate = ReadOggSampleRate(stream);
            if (sampleRate <= 0) return 0f;

            var granule = ReadOggLastGranule(stream);
            if (granule <= 0) return 0f;

            return (float)(granule / (double)sampleRate);
        }

        /// <summary> Enough of the first page to hold the Vorbis identification header. </summary>
        private const int HeaderProbeLength = 128;

        /// <summary> Longest an Ogg page can be, which bounds how far back the last one can start. </summary>
        private const int MaxPageLength = 65307;

        private static int ReadOggSampleRate(FileStream stream)
        {
            var head = new byte[HeaderProbeLength];
            stream.Position = 0;
            if (stream.Read(head, 0, head.Length) < head.Length) return 0;
            if (!Matches(head, 0, OggMagic)) return 0;

            // "\x01vorbis" opens the identification header; the sample rate sits 12 bytes into it,
            // after the packet type, the codec name, the version and the channel count.
            var identification = IndexOf(head, VorbisMagic);
            if (identification < 0 || identification + 16 > head.Length) return 0;

            return BitConverter.ToInt32(head, identification + VorbisMagic.Length + 5);
        }

        private static long ReadOggLastGranule(FileStream stream)
        {
            var window = (int)Math.Min(MaxPageLength, stream.Length);
            var tail = new byte[window];

            stream.Position = stream.Length - window;
            if (stream.Read(tail, 0, window) < window) return 0;

            for (var i = window - OggMagic.Length; i >= 0; i--)
            {
                if (!Matches(tail, i, OggMagic)) continue;
                if (i + 14 > window) continue;

                // Bytes 6..13 of a page header are its granule position, little-endian.
                var granule = BitConverter.ToInt64(tail, i + 6);
                if (granule > 0) return granule;
            }
            return 0;
        }

        // Chunks are walked, not assumed in a fixed order: tools that add metadata put chunks ahead of the
        // audio.
        private static float ReadWavSeconds(string path)
        {
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);

            if (stream.Length < 12) return 0f;
            if (!Matches(reader.ReadBytes(4), 0, RiffMagic)) return 0f;
            reader.ReadInt32();
            if (!Matches(reader.ReadBytes(4), 0, WaveMagic)) return 0f;

            var byteRate = 0;
            while (stream.Position + 8 <= stream.Length)
            {
                var id = reader.ReadBytes(4);
                var size = reader.ReadInt32();
                if (size < 0) return 0f;

                var next = stream.Position + size + (size & 1);

                if (Matches(id, 0, FmtChunk) && size >= 16)
                {
                    reader.ReadInt16();                        // format tag
                    reader.ReadInt16();                        // channels
                    reader.ReadInt32();                        // sample rate
                    byteRate = reader.ReadInt32();
                }
                else if (Matches(id, 0, DataChunk))
                {
                    return byteRate > 0 ? size / (float)byteRate : 0f;
                }

                if (next <= stream.Position && !Matches(id, 0, FmtChunk)) return 0f;
                stream.Position = Math.Min(next, stream.Length);
            }
            return 0f;
        }

        // ==================== MP3 ====================

        private static float ReadMp3Seconds(string path)
        {
            using var stream = new BufferedStream(File.OpenRead(path), Mp3BufferSize);
            var length = stream.Length;

            var start = SkipId3V2(stream);
            if (!TryFindFirstFrame(stream, start, out var first, out var header)) return 0f;

            var tagged = ReadVbrFrameCount(stream, first, header);
            if (tagged > 0) return (float)(tagged * (double)header.SamplesPerFrame / header.SampleRate);

            // No VBR header: count every frame. A CBR file and a VBR one answer alike, and exactly.
            long samples = 0;
            var position = first;
            var bytes = new byte[4];
            while (position + 4 <= length)
            {
                stream.Position = position;
                if (stream.Read(bytes, 0, 4) < 4) break;
                if (!Mp3FrameHeader.TryParse(bytes, 0, out var frame)) break;

                samples += frame.SamplesPerFrame;
                position += frame.Length;
            }

            return (float)(samples / (double)header.SampleRate);
        }

        private const int Mp3BufferSize = 4096;

        /// <summary> How far past the ID3v2 tag the first frame may start - encoders pad. </summary>
        private const int Mp3SyncSearchLength = 64 * 1024;

        private static long SkipId3V2(Stream stream)
        {
            var head = new byte[10];
            stream.Position = 0;
            if (stream.Read(head, 0, 10) < 10 || !Matches(head, 0, Id3Magic)) return 0;

            // A syncsafe size, 7 bits per byte; flag 0x10 says a 10-byte footer follows the tag.
            var size = (head[6] & 0x7F) << 21 | (head[7] & 0x7F) << 14 | (head[8] & 0x7F) << 7
                       | (head[9] & 0x7F);
            var footer = (head[5] & 0x10) != 0 ? 10 : 0;
            return 10 + size + footer;
        }

        // A sync is trusted only when the frame it promises is followed by another header or the file end:
        // album art and padding hold 0xFFE sequences by chance.
        private static bool TryFindFirstFrame(Stream stream, long start, out long first,
            out Mp3FrameHeader header)
        {
            first = 0;
            header = default;
            if (start < 0 || start >= stream.Length) return false;

            var window = (int)Math.Min(Mp3SyncSearchLength, stream.Length - start);
            var buffer = new byte[window];
            stream.Position = start;
            var read = stream.Read(buffer, 0, window);

            var next = new byte[4];
            for (var i = 0; i + 4 <= read; i++)
            {
                if (!Mp3FrameHeader.TryParse(buffer, i, out var candidate)) continue;

                var following = start + i + candidate.Length;
                if (following + 4 <= stream.Length)
                {
                    stream.Position = following;
                    if (stream.Read(next, 0, 4) < 4 || !Mp3FrameHeader.TryParse(next, 0, out _)) continue;
                }

                first = start + i;
                header = candidate;
                return true;
            }
            return false;
        }

        // Xing/Info sits after the first frame's side information, VBRI at a fixed 32 bytes; both carry
        // the frame count, which is the whole answer.
        private static long ReadVbrFrameCount(Stream stream, long first, in Mp3FrameHeader header)
        {
            var probe = new byte[Math.Min(header.Length, 64)];
            stream.Position = first;
            if (stream.Read(probe, 0, probe.Length) < probe.Length) return 0;

            var xing = 4 + header.SideInfoLength;
            if (Matches(probe, xing, XingMagic) || Matches(probe, xing, InfoMagic))
            {
                if (xing + 12 > probe.Length) return 0;
                var flags = ReadBigEndian(probe, xing + 4);
                return (flags & 1) != 0 ? ReadBigEndian(probe, xing + 8) : 0;
            }

            const int vbri = 4 + 32;
            if (Matches(probe, vbri, VbriMagic) && vbri + 18 <= probe.Length)
                return ReadBigEndian(probe, vbri + 14);

            return 0;
        }

        private static long ReadBigEndian(byte[] buffer, int offset)
            => (uint)(buffer[offset] << 24 | buffer[offset + 1] << 16 | buffer[offset + 2] << 8
                      | buffer[offset + 3]);

        /// <summary> One MPEG audio frame header: what it says about its own length and duration. </summary>
        private readonly struct Mp3FrameHeader
        {
            public readonly int SampleRate;
            public readonly int SamplesPerFrame;
            public readonly int Length;
            public readonly int SideInfoLength;

            private Mp3FrameHeader(int sampleRate, int samplesPerFrame, int length, int sideInfoLength)
            {
                SampleRate = sampleRate;
                SamplesPerFrame = samplesPerFrame;
                Length = length;
                SideInfoLength = sideInfoLength;
            }

            // [mpeg1 ? 0 : 1, layer - 1, bitrate index] in kbps; MPEG 2.5 shares MPEG 2's rows.
            private static readonly int[,,] Bitrates =
            {
                {
                    { 0, 32, 64, 96, 128, 160, 192, 224, 256, 288, 320, 352, 384, 416, 448 },
                    { 0, 32, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 384 },
                    { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 },
                },
                {
                    { 0, 32, 48, 56, 64, 80, 96, 112, 128, 144, 160, 176, 192, 224, 256 },
                    { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 },
                    { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 },
                },
            };

            private static readonly int[] SampleRates = { 44100, 48000, 32000 };

            public static bool TryParse(byte[] buffer, int offset, out Mp3FrameHeader header)
            {
                header = default;
                if (offset < 0 || offset + 4 > buffer.Length) return false;

                var b1 = buffer[offset + 1];
                var b2 = buffer[offset + 2];
                if (buffer[offset] != 0xFF || (b1 & 0xE0) != 0xE0) return false;

                var version = (b1 >> 3) & 0x3;     // 3 = MPEG 1, 2 = MPEG 2, 0 = MPEG 2.5, 1 = reserved
                var layerBits = (b1 >> 1) & 0x3;   // 3 = layer I, 2 = II, 1 = III, 0 = reserved
                var bitrateIndex = (b2 >> 4) & 0xF;
                var rateIndex = (b2 >> 2) & 0x3;
                if (version == 1 || layerBits == 0 || bitrateIndex is 0 or 15 || rateIndex == 3) return false;

                var mpeg1 = version == 3;
                var layer = 4 - layerBits;
                var sampleRate = SampleRates[rateIndex] >> (mpeg1 ? 0 : version == 2 ? 1 : 2);
                var bitrate = Bitrates[mpeg1 ? 0 : 1, layer - 1, bitrateIndex] * 1000;
                var padding = (b2 >> 1) & 0x1;
                var mono = ((buffer[offset + 3] >> 6) & 0x3) == 3;

                int samples, length;
                if (layer == 1)
                {
                    samples = 384;
                    length = (12 * bitrate / sampleRate + padding) * 4;
                }
                else
                {
                    samples = layer == 3 && !mpeg1 ? 576 : 1152;
                    length = samples / 8 * bitrate / sampleRate + padding;
                }

                if (length < 4) return false;

                var sideInfo = mpeg1 ? (mono ? 17 : 32) : (mono ? 9 : 17);
                header = new Mp3FrameHeader(sampleRate, samples, length, sideInfo);
                return true;
            }
        }

        private static readonly byte[] Id3Magic = { (byte)'I', (byte)'D', (byte)'3' };
        private static readonly byte[] XingMagic = { (byte)'X', (byte)'i', (byte)'n', (byte)'g' };
        private static readonly byte[] InfoMagic = { (byte)'I', (byte)'n', (byte)'f', (byte)'o' };
        private static readonly byte[] VbriMagic = { (byte)'V', (byte)'B', (byte)'R', (byte)'I' };

        private static readonly byte[] OggMagic = { (byte)'O', (byte)'g', (byte)'g', (byte)'S' };
        private static readonly byte[] VorbisMagic =
            { 0x01, (byte)'v', (byte)'o', (byte)'r', (byte)'b', (byte)'i', (byte)'s' };
        private static readonly byte[] RiffMagic = { (byte)'R', (byte)'I', (byte)'F', (byte)'F' };
        private static readonly byte[] WaveMagic = { (byte)'W', (byte)'A', (byte)'V', (byte)'E' };
        private static readonly byte[] FmtChunk = { (byte)'f', (byte)'m', (byte)'t', (byte)' ' };
        private static readonly byte[] DataChunk = { (byte)'d', (byte)'a', (byte)'t', (byte)'a' };

        private static bool Matches(byte[] buffer, int offset, byte[] pattern)
        {
            if (buffer == null || offset < 0 || offset + pattern.Length > buffer.Length) return false;
            for (var i = 0; i < pattern.Length; i++)
                if (buffer[offset + i] != pattern[i])
                    return false;
            return true;
        }

        private static int IndexOf(byte[] buffer, byte[] pattern)
        {
            for (var i = 0; i + pattern.Length <= buffer.Length; i++)
                if (Matches(buffer, i, pattern))
                    return i;
            return -1;
        }

        /// <summary> Only a logging category - BHLogger keys off the type it is given. </summary>
        private sealed class AudioDurationMarker { }
    }
}
