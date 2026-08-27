namespace BH.GamePlayer.Bots.Reflex.Models
{
    // Why a dash was spent, carried on the decision so a log can say it rather than a reader having
    // to infer it from three booleans that are no longer in scope. The three are genuinely different
    // situations and they fail differently, which is the whole reason they are not one flag.

    /// <summary>
    /// What made the bot spend its dash this frame.
    /// </summary>
    public enum ReflexDashReason : byte
    {
        /// <summary> It did not. </summary>
        None = 0,

        /// <summary> The best place to stand is outside walking range entirely. </summary>
        Reach = 1,

        /// <summary> It is inside walking range, but not before the hit lands - the dash buys TIME
        /// rather than distance. This is the ordinary reason a good player dashes and the one the
        /// first version was missing: it only ever asked whether a place was reachable at all. </summary>
        Time = 2,

        /// <summary> Every reachable cell ends in a hit and the hit lands inside the window a dash
        /// makes the avatar untouchable for - so the dash is spent on the i-frames, not on the move. </summary>
        Escape = 3,
    }
}
