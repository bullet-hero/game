using BH.SDK.Models.Primitives.Resources;
using UnityEngine;

namespace BH.Services.Shared.Audio
{
    // A role is a clip AND a gain (the library's clips sit far apart in loudness; editing the .ogg would fork
    // the asset). The gain MULTIPLIES into the channel; it lets two roles share a clip (Close and Confirm).

    /// <summary> One interface role's clip and the level it plays at. </summary>
    public readonly struct UiSoundEntry
    {
        /// <summary> The preset that plays it, or Null for a role the game deliberately does not
        /// sound. </summary>
        public readonly AudioResourceId Id;

        /// <summary> Where this role sits inside its channel, 0 to 1. </summary>
        public readonly float Gain;

        public UiSoundEntry(AudioResourceId id, float gain)
        {
            Id = id;
            Gain = Mathf.Clamp01(gain);
        }

        /// <summary> Built from a raw preset number. </summary>
        public UiSoundEntry(int id, float gain) : this(new AudioResourceId(id), gain)
        {
        }

        /// <summary> A role that plays nothing at all. </summary>
        public static UiSoundEntry Silent => new(AudioResourceId.Null, 0f);

        /// <summary> True when this role has a clip to play. </summary>
        public bool IsAudible => Id.IsValid() && Gain > 0f;
    }
}
