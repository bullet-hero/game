using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using Newtonsoft.Json;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> One text line per level event, by kind. Frames are global, as the file holds them. </summary>
    public static class AgentEventLines
    {
        public static List<string> Markers(Level level)
        {
            var lines = new List<string>();
            foreach (var marker in level.Game.Events.Markers)
            {
                var line = $"f{marker.Frame} \"{marker.Name}\"";
                if (!string.IsNullOrEmpty(marker.Description)) line += $" {marker.Description}";
                lines.Add(line);
            }

            return lines;
        }

        public static List<string> Beats(Level level)
        {
            var lines = new List<string>();
            foreach (var beat in level.Game.Events.Beats)
                lines.Add($"f{beat.Span.StartFrame}+{beat.Span.FrameDuration} \"{beat.Name}\" bpm:{Number(beat.BPM)} " +
                          $"offset:{Number(beat.Offset)} beats/bar:{beat.BeatsPerBar}");

            return lines;
        }

        public static List<string> Checkpoints(Level level)
        {
            var lines = new List<string>();
            foreach (var checkpoint in level.Game.Events.Checkpoints)
            {
                var position = JsonConvert.SerializeObject(AgentValueCodec.Encode(checkpoint.Position));
                lines.Add($"f{checkpoint.Frame} \"{checkpoint.Name}\" active:{Flag(checkpoint.Active)} " +
                          $"space:{checkpoint.Space} pos:{position} restoreHealth:{Flag(checkpoint.RestoreHealth)}");
            }

            return lines;
        }

        public static List<string> Audio(Level level)
        {
            var tracks = new List<LevelTrack>(level.Audio.Tracks.Values);
            tracks.Sort((a, b) => a.AudioId.value.CompareTo(b.AudioId.value));

            var lines = new List<string>();
            foreach (var track in tracks)
                lines.Add($"audio#{track.AudioId.value} \"{track.Name}\" f{track.Span.StartFrame}+" +
                          $"{track.Span.FrameDuration} resource:{track.AudioResourceId.value} " +
                          $"volume:{Number(track.Volume)} speed:{Number(track.Speed)} " +
                          $"offsetSeconds:{Number(track.OffsetTime)} layer:{track.AudioLayer}");

            return lines;
        }

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static string Flag(bool value) => value ? "true" : "false";
    }
}
