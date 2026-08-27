using System;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // A STALE ROUTE IS WORSE THAN NO ROUTE: it plays confidently into a hazard, and it looks like the
    // bot being bad rather than like the bot being wrong about which level it is on. So the route
    // carries the identity of what it was baked against, and the follower re-checks it against the
    // live values EVERY FRAME rather than trusting an Invalidate to have arrived.
    //
    // The three fields are the three things a route is a function of:
    //
    //   Seed         - randomness here is ADDRESSED, not drawn, so the same seed replays the same
    //                  level on any device in any job order. A different seed is a different level.
    //   Framerate    - what a level frame MEANS in seconds, and therefore how far the avatar gets
    //                  between two waypoints.
    //   FrameDuration- how long the level is. It moving means the level did.
    //
    // A LEVEL BEING RESTARTED IS NOT A LEVEL CHANGING, and this key is what says so. Every other bot
    // drops what it knows on a start, a stop and a scrub, because what it knows is about the next
    // fraction of a second; a route is about the LEVEL, so it survives all three and a restart replays
    // it exactly. That is also why nothing here counts invalidations.
    //
    // THE PRICE IS STATED RATHER THAN HIDDEN: an in-place EDIT changes the level without changing any
    // of these three, so a route baked before it would go on being played after it. That is precisely
    // why this bot bakes on the game screen only and declines in the editor's own preview - the one
    // place a level changes under a running bot.
    //
    // WHAT IS DELIBERATELY NOT IN IT: the avatar's speeds and radius. They are read per FRAME from
    // the level's own Player tracks, which a level animates freely - so they are an input to the
    // plan, not a constant of it, and a route baked against a level that speeds the player up
    // halfway through is still the right route for that level.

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
