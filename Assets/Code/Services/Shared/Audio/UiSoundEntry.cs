using BH.SDK.Models.Primitives.Resources;
using UnityEngine;

namespace BH.Services.Shared.Audio
{
    // A ROLE IS A CLIP AND A LEVEL, not just a clip. The library was recorded by somebody else for
    // nobody in particular, so two clips that both suit their roles can still sit a long way apart
    // in loudness - a glass chime carries much further than a dry click at the same nominal volume.
    // Balancing that by editing the .ogg files would fork the asset from the set it came from and
    // put the number somewhere no reader would look for it; a per-role gain keeps the files
    // untouched and the mix in one table.
    //
    // IT IS ALSO WHAT LETS TWO ROLES SHARE A CLIP AND STILL DIFFER. Close and Confirm are the same
    // glass today and are not the same event - confirming is the louder of the two, because it
    // reports work that finished rather than a window going away.
    //
    // THE GAIN MULTIPLIES INTO THE CHANNEL, it does not replace it: the player's own fader is still
    // what decides how loud the interface is, and this only sets where one role sits inside it.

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
