using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    // One entry type for every attack, moved by ONE Burst job. Not a keyframe track: an inframe object holds
    // one keyframe per field, so motion is written from outside every frame (ReflexProfile.MenuArena).

    /// <summary> One live hazard in an arena - the menu's background or the sandbox. </summary>
    public struct ArenaHazard
    {
        /// <summary> World units per second, in the camera's own frame. </summary>
        public float2 Velocity;

        /// <summary> Radians per second. </summary>
        public float AngularVelocity;

        /// <summary> Size at birth and at the end of <see cref="Life"/>; equal means a fixed size. </summary>
        public float2 SizeStart;

        public float2 SizeEnd;

        /// <summary> Seconds lived, and how many it gets. </summary>
        public float Age;

        public float Life;

        // The stored colour is FULL STRENGTH: the drawn alpha is this times the computed fade.

        /// <summary> Colour at full strength. The alpha actually drawn is this one times the fade. </summary>
        public float4 Color;

        /// <summary> Seconds the fade in and the fade out each take. </summary>
        public float FadeSeconds;

        /// <summary> Whether this slot holds a hazard at all. Written only on the main thread - the
        /// motion job reads it and never clears it, so despawning stays one owner's job. </summary>
        public bool Alive;
    }
}