using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.SDK.Agent;

namespace BH.Services.Shared.Agent
{
    // Works on bytes: 0x0A never occurs inside a UTF-8 multi-byte sequence, so a split character is
    // safe. Empty lines are dropped. Pure, so the partial-read cases are tested without a socket.

    /// <summary> Cuts a byte stream into newline-terminated UTF-8 lines, whatever the read sizes. </summary>
    public sealed class AgentLineFramer
    {
        private readonly int _maxLineBytes;
        private readonly MemoryStream _pending = new MemoryStream();
        private bool _overflowed;

        public AgentLineFramer(int maxLineBytes = AgentProtocol.MaxMessageBytes) => _maxLineBytes = maxLineBytes;

        /// <summary> Bytes of an unfinished line held so far. </summary>
        public int PendingBytes => (int)_pending.Length;

        /// <summary> Feeds a read; appends each completed line to <paramref name="lines"/>. False when a line
        /// is longer than the limit - the framer is then dead and the connection is to be closed. </summary>
        public bool Push(byte[] data, int offset, int count, List<string> lines)
        {
            if (_overflowed) return false;

            var start = offset;
            var end = offset + count;

            while (start < end)
            {
                var newline = Array.IndexOf(data, (byte)AgentProtocol.LineTerminator, start, end - start);
                var segmentEnd = newline < 0 ? end : newline;
                var length = segmentEnd - start;

                if (_pending.Length + length > _maxLineBytes)
                {
                    _overflowed = true;
                    _pending.SetLength(0);
                    return false;
                }

                _pending.Write(data, start, length);
                if (newline < 0) break;

                if (_pending.Length > 0)
                    lines.Add(Encoding.UTF8.GetString(_pending.GetBuffer(), 0, (int)_pending.Length));

                _pending.SetLength(0);
                start = newline + 1;
            }

            return true;
        }
    }
}
