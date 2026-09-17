using System;
using System.IO;
using BH.Shared.Logging;

namespace BH.Services.GameEditor.Services
{
    // How long a song is, WITHOUT decoding it. The obvious way to answer this is to load the file
    // as an AudioClip and read clip.length, and that is the wrong shape here twice over: it is
    // asynchronous, while the folder is read synchronously before the import runs at all, and it
    // decodes a several-megabyte file to learn one number that is written in its header.
    //
    // Both formats an Afterbeat level folder can hold carry the length in a place a few reads
    // away. Anything else - an .mp3, whose length is genuinely expensive to know exactly because a
    // variable-bitrate file has to be walked frame by frame - answers zero, which the importer
    // reads as "unknown" and falls back to measuring the level's content.
    //
    // It lives beside ABFolderService because that was its only caller. There are two now -
    // EditorCreateLevelView reads a picked song's length here so a new audio level is as long as its
    // music - and both are in this assembly, so it stays. A caller from another layer is what would
    // move it down.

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
                    _ => 0f,
                };
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<ABFolderServiceMarker>(
                    $"Could not read the duration of '{path}': {exception.Message}");
                return 0f;
            }
        }

        // An Ogg stream is a chain of pages, each starting with "OggS". The LAST page's granule
        // position is the total sample count, and the sample rate is in the Vorbis identification
        // header inside the first page - so the duration is those two numbers and nothing else has
        // to be touched. The last page is found by scanning backwards over a tail window rather
        // than walking every page forward, since a page is at most ~64 KB.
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

        // A RIFF/WAVE file states its own sample rate and byte rate in the fmt chunk and the sample
        // count as the size of the data chunk, so the duration is one division. Chunks are walked
        // rather than assumed to be in a fixed order, which they are not in files written by tools
        // that add metadata ahead of the audio.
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
        private sealed class ABFolderServiceMarker { }
    }
}
