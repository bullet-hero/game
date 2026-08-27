using System;
using BH.GamePlayer.Bots.Reflex;

namespace BH.GamePlayer.Bots.Reflex.Models
{
    // What the cached ring is an answer TO. Everything the lookahead could not notice by itself lives
    // here, and the whole validity test is "does this key still describe the tick being asked about".
    //
    // Stride is SIGNED, and that one decision is the whole of reverse playback: the window follows the
    // direction of time with no branch anywhere else. Stride 0 is not a degenerate stride, it is the
    // frozen mode - the level is paused, every slot would hold the same frame, and building K copies
    // of one grid is K times the work for none of the information. See ReflexMath.ResolveStride.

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

        // WHOLE slots, and the remainder is deliberately ignored. The first version demanded that the
        // playhead land exactly on a slot boundary and threw the ring away otherwise - which is fine
        // at a stride of one frame and catastrophic at any other: at a stride of three the playhead
        // misses the boundary on two ticks out of three, so the window was destroyed and re-anchored
        // on two ticks out of three and never grew past a slot or two. The bot then had no lookahead
        // at all (it read as "only sees what is already on screen"), never went warm, and therefore
        // never dashed - while paying for a rebuild every tick.
        //
        // Ignoring the remainder is sound because the HEAD SLOT IS ALWAYS RE-RASTERIZED FROM THE LIVE
        // FRAME (see ReflexLookahead.Advance): the anchor only decides which frames the FUTURE slots
        // sample, and being up to a stride off on a half-second window is immaterial. What the ring
        // must not do is silently sample the past, which is what the sign check below covers.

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