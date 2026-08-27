using System;
using BH.Services.Shared.Avatars;

namespace BH.Services.Root.Services.Bots
{
    // ONE BOT, ONE DRIVER, AND THE CONTRACT IS DELIBERATELY THIN. What a bot IS - a clearance field
    // sampled every frame, a route baked before the run, anything after those - is entirely its own;
    // what every bot must be is exactly this: something that can be told the level moved, and that
    // can be asked for one frame of input.
    //
    // THE bool IS THE WHOLE REASON A SECOND BOT COULD SHIP AT ALL. `false` is not a failure, it is
    // the contract's second legal answer: "not me, let the player steer". A bot that is chosen but
    // not implemented, one that has nothing baked for this level, one that hands control back on the
    // frames it has no opinion about - all three are ordinary, and the fall-through at
    // BaseAvatarService.GetInput was already written for them.
    //
    // WHAT IS NOT HERE, ON PURPOSE:
    // - No "is this bot on". The screen decides that (BotKind on the launch in game, on the settings
    //   in the editor), and BotService is handed the answer rather than asking for it.
    // - No diagnostics surface. The editor's overlays read a Reflex lookahead, and hoisting that
    //   shape up here would make every future bot pretend to have a clearance grid. A host that wants
    //   Reflex's numbers asks BotService for the Reflex driver by name.
    // - No per-frame caching. BotService owns that, so a driver is ticked exactly once per frame and
    //   may keep state that assumes it.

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
