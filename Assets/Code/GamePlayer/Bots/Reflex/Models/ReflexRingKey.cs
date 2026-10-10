using System;
using BH.GamePlayer.Bots.Reflex;

namespace BH.GamePlayer.Bots.Reflex.Models
{
    // What the cached ring is an answer TO; the validity test is "does this key still describe this tick".
    // Stride is SIGNED, which is all of reverse playback. Stride 0 is the frozen mode (paused: every
    // slot would be the same frame). See ReflexMath.ResolveStride.

    /// <summary>
    /// Identity of a cached lookahead ring: which frame it starts at, how it steps, and what it was
    /// built against.
    /// </summary>
    public readonly struct ReflexRingKey : IEquatable<ReflexRingKey>
    {
        /// <summary> Level frame the head slot holds. </summary>
        public readonly int AnchorFrame;

        /// <summary> Frames between two slots, signed by the direction of time. 0 means frozen. </summary>
        public readonly int Stride;

        public readonly int Framerate;
        public readonly uint Seed;

        /// <summary> Bumped by the host whenever the level's CONTENT changed under a playhead that did
        /// not move - an edit, an undo, a history jump, a reseed. </summary>
        public readonly int LevelVersion;

        public ReflexRingKey(int anchorFrame, int stride, int framerate, uint seed, int levelVersion)
        {
            AnchorFrame = anchorFrame;
            Stride = stride;
            Framerate = framerate;
            Seed = seed;
            LevelVersion = levelVersion;
        }

        public static ReflexRingKey Invalid => new(0, 0, 0, 0u, -1);

        /// <summary> The level is paused: the head slot is the only slot there is. </summary>
        public bool IsFrozen => Stride == 0;

        // WHOLE slots, the remainder deliberately ignored: demanding an exact slot boundary destroys the
        // ring on most ticks at any stride but 1. The head slot is always re-rasterized from the live
        // frame (ReflexLookahead.Advance); the sign check below stops sampling the past.

        /// <summary> How many whole slots the ring has to roll forward to cover
        /// <paramref name="frame"/>, or -1 if it cannot - the playhead moved against the direction of
        /// time, so what this ring holds is no longer the future. </summary>
        public int SlotsAdvanced(int frame)
        {
            var delta = frame - AnchorFrame;
            if (IsFrozen) return delta == 0 ? 0 : -1;

            // Integer division truncates towards zero, so a sub-slot step in either direction reads
            // as "stay" - which is what keeps a frame of jitter from re-anchoring anything.
            var advanced = delta / Stride;
            return advanced >= 0 ? advanced : -1;
        }

        public bool Equals(ReflexRingKey other)
            => AnchorFrame == other.AnchorFrame && Stride == other.Stride
                                                && Framerate == other.Framerate && Seed == other.Seed
                                                && LevelVersion == other.LevelVersion;

        public override bool Equals(object obj) => obj is ReflexRingKey other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(AnchorFrame, Stride, Framerate, Seed, LevelVersion);
    }
}