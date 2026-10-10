using System;
using BH.Services.Shared.Avatars;

namespace BH.Services.Root.Services.Bots
{
    // The contract stays thin: tell it the level moved, ask it for one frame of input. false is the
    // second legal answer ("not me, let the player steer"). No on/off, no diagnostics, no caching
    // here - Docs/Bots/README.md section 4.

    /// <summary> One bot: told when the level moved, asked for one frame of input. </summary>
    public interface IBotDriver : IDisposable
    {
        /// <summary> Drops whatever this driver worked out about the level being played. Called on
        /// every discontinuity - a load, a start, a stop, an edit, a scrub, a reseed. </summary>
        void Invalidate();

        /// <summary> This frame's input, or false to leave the avatar to the player's own device.
        /// Asked at most once per frame per driver. </summary>
        bool TryGetInput(AvatarController controller, out AvatarInput input);
    }
}
