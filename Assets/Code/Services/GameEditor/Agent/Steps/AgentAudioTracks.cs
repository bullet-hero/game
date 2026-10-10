using System.Collections.Generic;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Keyframes;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> Where an audio track keeps each animated track. </summary>
    public static class AgentAudioTracks
    {
        public static bool TryParse(string name, out KeyTrack track)
        {
            track = default;
            if (string.Equals(name, "volume", System.StringComparison.OrdinalIgnoreCase)) track = KeyTrack.Volume;
            else if (string.Equals(name, "stereoPan", System.StringComparison.OrdinalIgnoreCase))
                track = KeyTrack.StereoPan;
            else return false;

            return true;
        }

        public static List<FloatKey> GetList(LevelTrack track, KeyTrack which)
            => which == KeyTrack.Volume ? track.Effects.Volumes : track.Effects.StereoPans;
    }
}
