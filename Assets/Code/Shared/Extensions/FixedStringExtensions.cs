using System;
using System.Diagnostics;
using BH.Shared.Logging;
using Unity.Collections;
using UnityEngine.Assertions;
using Debug = UnityEngine.Debug;

namespace BH.Shared.Extensions
{
    public static class FixedStringExtensions
    {
        public static unsafe int FillBuffer<T>(ref this T fs, char[] buffer, int offset)
            where T : unmanaged, INativeList<byte>, IUTF8Bytes
        {
            var capacity = fs.Length * 2;
            Assert.IsTrue(buffer.Length >= offset + capacity,
                $"Buffer is too small, with offset {offset} not enough bytes {buffer.Length - offset}/{capacity}");
            
            fixed (char* ptr = buffer)
            {
                Unicode.Utf8ToUtf16(fs.GetUnsafePtr(), fs.Length, ptr + offset, out var length, capacity);
                return length;
            }
        }

        public static unsafe TFixedString TruncateToFixedString<TFixedString>(this string s)
            where TFixedString : unmanaged, INativeList<byte>, IUTF8Bytes
        {
            var fs = new TFixedString();
            if (string.IsNullOrEmpty(s)) return fs;
            
            fixed (char* chars = s)
            {
                var error = TruncateCopy(fs.GetUnsafePtr(), out var utf8Len, fs.Capacity, chars, s.Length);
                fs.Length = utf8Len;
                CheckCopyError(error, s);
            }
            return fs;
        }
        
        private static unsafe CopyError TruncateCopy(byte *dest, out int destLength, int destUTF8MaxLengthInBytes, char *src, int srcLength)
        {
            var error = Unicode.Utf16ToUtf8(src, srcLength, dest, out destLength, destUTF8MaxLengthInBytes);

            if (error == ConversionError.Overflow)
            {
                BHLogger.LogWarning($"Too long text, truncate {srcLength}=>{destLength}", null, nameof(FixedStringExtensions));
                return CopyError.None;
            }
            if (error == ConversionError.None)
                return CopyError.None;
            return CopyError.Truncation;
        }
        
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        static void CheckCopyError(CopyError error, string source)
        {
            if (error != CopyError.None)
                throw new ArgumentException($"FixedString4096Bytes: {error} while copying \"{source}\"");
        }
    }
}