using System;
using System.Collections.Generic;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    /// <summary> Parses <c>ffmpeg -hide_banner -encoders</c>: a legend, a <c>------</c> line, then one
    /// encoder per line as six flag characters, the name and a description. </summary>
    public static class FfmpegEncoderList
    {
        private const string Separator = "------";

        /// <summary> Every encoder name the output lists; empty when it holds no separator line. </summary>
        public static HashSet<string> Parse(string text)
        {
            var encoders = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return encoders;

            var listing = false;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (!listing)
                {
                    listing = line == Separator;
                    continue;
                }

                if (line.Length == 0) continue;

                var tokens = line.Split(new[] { ' ', '\t' }, 3, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 2 || tokens[0].Length != 6) continue;
                encoders.Add(tokens[1]);
            }

            return encoders;
        }
    }
}
