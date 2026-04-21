using System;
using Unity.Collections;
using UnityEngine;

namespace BH.Shared.Extensions
{
    public static class FixedStringExtensions
    {
        public static unsafe int FillBuffer<T>(ref this T fs, char[] buffer, int offset)
            where T : unmanaged, INativeList<byte>, IUTF8Bytes
        {
            var capacity = fs.Length * 2;
            Debug.Assert(buffer.Length >= offset + capacity,
                $"Buffer is too small, with offset {offset} not enough bytes {buffer.Length - offset}/{capacity}");
            
            fixed (char* ptr = buffer)
            {
                Unicode.Utf8ToUtf16(fs.GetUnsafePtr(), fs.Length, ptr + offset, out var length, capacity);
                return length;
            }
        }
    }
}