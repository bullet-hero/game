using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BH.SDK.Agent;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Agent.Steps;

namespace BH.Services.GameEditor.Agent.Music
{
    /// <summary> <c>music.check</c>: object starts and keyframes whose global frame sits further than a
    /// tolerance from the nearest beat of the segment covering it. A frame no segment covers, or one before
    /// the grid's first beat (the lead-in), is counted, not judged. </summary>
    public static class MusicCheck
    {
        /// <summary> One line per object and off-grid frame, by object id then frame. </summary>
        public static List<string> Lines(IObjectScope scope, MusicGrid grid, int from, int to, int tolerance,
            out int checkedFrames, out int outside)
        {
            checkedFrames = 0;
            outside = 0;
            var lines = new List<string>();
            var frames = new SortedDictionary<int, List<string>>();
            var firstBeat = grid.TryFrameOfBeat(1, out var first, out _) ? first : int.MinValue;

            foreach (var obj in scope.Objects.Values.OrderBy(o => o.ObjectId.value))
            {
                frames.Clear();
                Collect(obj, from, to, frames);

                foreach (var pair in frames)
                {
                    if (pair.Key < firstBeat || !MusicBeats.TryNearest(grid, pair.Key, out var beat, out var delta))
                    {
                        outside++;
                        continue;
                    }

                    checkedFrames++;
                    if (Math.Abs(delta) <= tolerance) continue;

                    lines.Add($"#{obj.ObjectId.value} {AgentObjectLines.TypeOf(obj)} \"{obj.Name}\" " +
                              $"{string.Join(",", pair.Value)} f{Number(pair.Key)}: {(delta > 0 ? "+" : "")}" +
                              $"{Number(delta)} from beat f{Number(beat.Frame)} ({beat.BarBeat})");
                }
            }

            return lines;
        }

        // The start, then every keyframe's global frame, named by what sits there.
        private static void Collect(RectObject obj, int from, int to, SortedDictionary<int, List<string>> frames)
        {
            var span = obj.Span;
            Add(frames, span.StartFrame, "start", from, to);

            foreach (var name in AgentKeyTracks.Names)
            {
                AgentKeyTracks.TryParse(name, out var track);
                if (AgentKeyTracks.WhyNotOn(track, obj) != null) continue;

                var list = AgentKeyTracks.GetList(track, obj);
                if (list == null) continue;
                foreach (var item in list)
                    if (item is IKeyframe key)
                        Add(frames, span.ToGlobalFrame(key.Frame), name, from, to);
            }
        }

        private static void Add(SortedDictionary<int, List<string>> frames, int frame, string what, int from, int to)
        {
            if (frame < from || frame > to) return;
            if (!frames.TryGetValue(frame, out var list)) frames[frame] = list = new List<string>();
            if (!list.Contains(what)) list.Add(what);
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
