using System;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // What a route is a function of: seed (addressed randomness), framerate and frame duration. The
    // follower re-checks it against the live values EVERY FRAME. Avatar speeds and radius are NOT in it:
    // they are read per frame from the level's tracks. Restart is not a change, an edit is: WARM_BOT.md s5.

    /// <summary> Which run a baked route belongs to. </summary>
    public readonly struct WarmBakeKey : IEquatable<WarmBakeKey>
    {
        /// <summary> The resolved seed the level plays under. </summary>
        public readonly uint Seed;

        /// <summary> Frames per second the level is authored at. </summary>
        public readonly int Framerate;

        /// <summary> How many frames the level holds. </summary>
        public readonly int FrameDuration;

        public WarmBakeKey(uint seed, int framerate, int frameDuration)
        {
            Seed = seed;
            Framerate = framerate;
            FrameDuration = frameDuration;
        }

        /// <summary> The key no route can carry - what an unbaked driver compares as. </summary>
        public static WarmBakeKey Invalid => new(0u, 0, 0);

        /// <summary> Whether this names a real run at all. </summary>
        public bool IsValid => Framerate > 0 && FrameDuration > 0;

        public bool Equals(WarmBakeKey other)
            => Seed == other.Seed && Framerate == other.Framerate
                                  && FrameDuration == other.FrameDuration;

        public override bool Equals(object obj) => obj is WarmBakeKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Seed, Framerate, FrameDuration);

        public override string ToString() => $"seed {Seed} fps {Framerate} frames {FrameDuration}";
    }
}
