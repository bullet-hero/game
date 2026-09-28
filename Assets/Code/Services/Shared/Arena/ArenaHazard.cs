using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    // ONE ENTRY TYPE FOR EVERY ATTACK, AND THAT IS THE WHOLE DECOMPOSITION. An attack preset decides
    // WHERE things start and how they are aimed; nothing about how they move is its own. So the
    // motion is one Burst job over one array, and the per-frame cost does not grow with the number of
    // attack kinds - a growing ring is a size ramp, a sweeping beam is an angular velocity, a volley
    // is a velocity. Three fields, not three systems.
    //
    // Nothing here is a keyframe track. A hazard is an INFRAME object, which holds exactly one
    // keyframe per field, so its motion is written every frame from the outside rather than evaluated
    // from the level - see ReflexProfile.MenuArena for what that costs the bot and why it is fine.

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

        // THE COLOUR IS PART OF THE ENTRY BECAUSE THE ALPHA IS ANIMATED. A hazard fades in when it is
        // born and out as it dies, so what is written into the level state every frame is this colour
        // with a computed alpha - the stored one is the FULL-STRENGTH value, never what is on screen
        // right now. An attack that wants its own colour therefore gets it for free.

        /// <summary> Colour at full strength. The alpha actually drawn is this one times the fade. </summary>
        public float4 Color;

        /// <summary> Seconds the fade in and the fade out each take. </summary>
        public float FadeSeconds;

        /// <summary> Whether this slot holds a hazard at all. Written only on the main thread - the
        /// motion job reads it and never clears it, so despawning stays one owner's job. </summary>
        public bool Alive;
    }
}