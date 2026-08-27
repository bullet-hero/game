using BH.Services.Shared.Avatars;

namespace BH.Services.Root.Services.Bots
{
    // WARM BOT v1, AND IT DRIVES NOTHING YET. Choosing it is already meaningful: the kind exists, it
    // is stored, it survives a settings round trip, it appears in every picker, and it declines - so
    // the player keeps their own controls and nothing anywhere has to special-case "the bot that is
    // not finished". That is what the bool on IBotDriver was for.
    //
    // WHY IT IS A DIFFERENT BOT RATHER THAN A SETTING ON THE REFLEX ONE. Reflex knows nothing about
    // the level until it plays it: it looks a fraction of a second ahead, every frame, and pays for
    // that lookahead for as long as it runs - which is why it can be cornered by a pattern that had
    // to be entered correctly a second earlier. A warm bot inverts both halves. It works the route
    // out ONCE, before the run, against the whole level rather than a horizon, and then plays it
    // back - so what it costs is a bake rather than a frame budget, and what it can do is commit to
    // a plan no amount of lookahead would have found.
    //
    // Neither replaces the other. A baked route is only as good as the level being deterministic and
    // unchanged, which is exactly what an editor scrubbing through an edit is not - so the reflex bot
    // stays the one that works everywhere, and this one is the one that can be good.
    //
    // WHAT HAS TO EXIST BEFORE IT PLAYS is recorded in Docs/Bots/WARM_BOT.md rather than here.

    /// <summary> The baked-route bot. Not implemented yet: it hands the avatar back to the player. </summary>
    public sealed class WarmBotDriver : IBotDriver
    {
        public void Invalidate()
        {
        }

        public bool TryGetInput(AvatarController controller, out AvatarInput input)
        {
            input = AvatarInput.None;
            return false;
        }

        public void Dispose()
        {
        }
    }
}
