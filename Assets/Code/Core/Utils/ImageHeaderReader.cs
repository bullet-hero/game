namespace BH.Core.Utils
{
    /// <summary> Which container an image file is in, as far as anything here needs to know. </summary>
    public enum ImageFileFormat : byte
    {
        /// <summary> Not a container this reader recognises - including EXR, which Unity loads but
        /// nothing here reasons about. </summary>
        Unknown = 0,

        /// <summary> PNG. May or may not carry alpha, which is the whole reason this reader
        /// exists. </summary>
        Png = 1,

        /// <summary> JPEG. Never carries alpha. </summary>
        Jpeg = 2,
    }

    /// <summary>
    /// What a file's own header says about the image, read without decoding a single pixel.
    /// </summary>
    public readonly struct ImageHeader
    {
        public readonly ImageFileFormat Format;
        public readonly int Width;
        public readonly int Height;

        /// <summary> Whether the file can hold a pixel that is not fully opaque. A PNG without an
        /// alpha channel and without a tRNS chunk cannot, and neither can any JPEG. </summary>
        public readonly bool HasAlpha;

        public ImageHeader(ImageFileFormat format, int width, int height, bool hasAlpha)
        {
            Format = format;
            Width = width;
            Height = height;
            HasAlpha = hasAlpha;
        }

        public bool IsValid => Format != ImageFileFormat.Unknown && Width > 0 && Height > 0;

        public override string ToString() => IsValid
            ? $"{Format} {Width}x{Height}{(HasAlpha ? " alpha" : string.Empty)}"
            : "invalid";
    }

    // Reading 33 bytes answers two questions a decode cannot answer cheaply, and both decide how the
    // image is loaded rather than what it looks like afterwards:
    //
    // - HOW BIG IS IT. The size cap has to be applied while decoding, not after: a 8192 image that
    //   is decoded first and scaled down second still costs its full 256 MB for the moment in
    //   between, which is precisely the moment a phone dies.
    // - CAN IT BE TRANSPARENT AT ALL. ImageConversion.LoadImage picks the texture format from the
    //   CONTAINER, not from the content - every PNG becomes ARGB32 whether or not it has an alpha
    //   channel - and an alpha channel is what puts a shape on the transparent render path
    //   (ShapeInstancesGroup.IsFormatOpaque reads the format alone). So an ordinary opaque PNG paid
    //   for blending, and for the early-Z it could not do, forever. Content is deliberately NOT
    //   scanned: reading every pixel of every user image at load is exactly the cost Core's CLAUDE.md
    //   rejected, while the header is free and already correct for the case that matters.
    //
    // Anything unrecognised reads back as an invalid header, which every caller treats as "no
    // information" and loads exactly the way it did before.

    /// <summary>
    /// Reads what a PNG's or JPEG's header states - size, and whether alpha is possible at all -
    /// without decoding the image.
    /// </summary>
    public static class ImageHeaderReader
    {
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        // Where the chunk after IHDR starts: 8 signature + 4 length + 4 type + 13 payload + 4 CRC.
        private const int PngFirstChunkOffset = 33;
        private const int PngColorTypeOffset = 25;

        private const byte PngColorGreyAlpha = 4;
        private const byte PngColorTrueAlpha = 6;

        /// <summary> Reads <paramref name="bytes"/>' header. Returns an invalid header for anything
        /// that is not a PNG or a JPEG, or for a file too truncated to say. </summary>
        public static ImageHeader Read(byte[] bytes)
        {
            if (bytes == null) return default;
            if (IsPng(bytes)) return ReadPng(bytes);
            if (IsJpeg(bytes)) return ReadJpeg(bytes);
            return default;
        }

        // ANSWERS FROM THE SIGNATURE ALONE, which is a weaker question than Read's and deliberately
        // so: a JPEG whose frame header sits past the bytes on hand - or is missing outright -
        // reads back as an invalid ImageHeader, and a caller naming a FILE after its container must
        // not call that file "not a JPEG". 33 bytes are enough to answer it.

        /// <summary> Which container these bytes are in, without the size walk <see cref="Read"/>
        /// performs. </summary>
        public static ImageFileFormat ReadFormat(byte[] bytes)
        {
            if (bytes == null) return ImageFileFormat.Unknown;
            if (IsPng(bytes)) return ImageFileFormat.Png;
            if (IsJpeg(bytes)) return ImageFileFormat.Jpeg;
            return ImageFileFormat.Unknown;
        }

        private static bool IsPng(byte[] bytes)
        {
            if (bytes.Length < PngFirstChunkOffset) return false;
            for (var i = 0; i < PngSignature.Length; i++)
                if (bytes[i] != PngSignature[i])
                    return false;
            return bytes[12] == 'I' && bytes[13] == 'H' && bytes[14] == 'D' && bytes[15] == 'R';
        }

        private static bool IsJpeg(byte[] bytes)
            => bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xD8;

        private static ImageHeader ReadPng(byte[] bytes)
        {
            var width = ReadBigEndian32(bytes, 16);
            var height = ReadBigEndian32(bytes, 20);
            var colorType = bytes[PngColorTypeOffset];

            var hasAlpha = colorType == PngColorGreyAlpha || colorType == PngColorTrueAlpha
                                                          || HasTransparencyChunk(bytes);

            return new ImageHeader(ImageFileFormat.Png, width, height, hasAlpha);
        }

        // tRNS makes a palette or a single colour transparent in a file whose colour type carries no
        // alpha channel, and it is required to appear before the first IDAT - so the walk stops at
        // the image data rather than reading the whole file.
        private static bool HasTransparencyChunk(byte[] bytes)
        {
            var position = PngFirstChunkOffset;
            while (position + 8 <= bytes.Length)
            {
                var length = ReadBigEndian32(bytes, position);
                if (length < 0) return false;

                var type = position + 4;
                if (bytes[type] == 't' && bytes[type + 1] == 'R' && bytes[type + 2] == 'N' && bytes[type + 3] == 'S')
                    return true;
                if (bytes[type] == 'I' && bytes[type + 1] == 'D' && bytes[type + 2] == 'A' && bytes[type + 3] == 'T')
                    return false;
                if (bytes[type] == 'I' && bytes[type + 1] == 'E' && bytes[type + 2] == 'N' && bytes[type + 3] == 'D')
                    return false;

                var next = position + 12L + length;
                if (next > bytes.Length) return false;
                position = (int)next;
            }

            return false;
        }

        // JPEG carries its size in whichever Start Of Frame marker the encoder chose (C0 baseline,
        // C1 extended, C2 progressive, ...), so the walk is over segments rather than a fixed
        // offset. C4/C8/CC share the Cx range and are NOT frame headers - reading a size out of a
        // Huffman table is how this goes wrong.
        private static ImageHeader ReadJpeg(byte[] bytes)
        {
            var position = 2;
            while (position + 4 <= bytes.Length)
            {
                if (bytes[position] != 0xFF)
                {
                    position++;
                    continue;
                }

                var marker = bytes[position + 1];

                // Fill bytes, and the markers that carry no payload at all.
                if (marker == 0xFF)
                {
                    position++;
                    continue;
                }

                if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    position += 2;
                    continue;
                }

                if (marker == 0xD9 || marker == 0xDA) return default; // end of file, or entropy data

                var length = ReadBigEndian16(bytes, position + 2);
                if (length < 2) return default;

                var isFrameHeader = marker >= 0xC0 && marker <= 0xCF
                                                   && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (isFrameHeader)
                {
                    if (position + 9 > bytes.Length) return default;

                    var height = ReadBigEndian16(bytes, position + 5);
                    var width = ReadBigEndian16(bytes, position + 7);
                    return new ImageHeader(ImageFileFormat.Jpeg, width, height, false);
                }

                position += 2 + length;
            }

            return default;
        }

        private static int ReadBigEndian32(byte[] bytes, int offset)
            => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

        private static int ReadBigEndian16(byte[] bytes, int offset)
            => (bytes[offset] << 8) | bytes[offset + 1];
    }
}