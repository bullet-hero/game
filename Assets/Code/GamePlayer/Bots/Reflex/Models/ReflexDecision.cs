using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Models
{
    // What the bot decided this tick, as plain data. It is deliberately NOT an AvatarInput: that type
    // lives in Services.Shared, which this assembly sits below and cannot see. The Services layer does
    // the one-line conversion, and that boundary is also what keeps every rule here testable in
    // GamePlayer.Tests rather than in an assembly that has no test project at all.

    /// <summary>
    /// One frame of bot output: where to go, which way that is, and whether to spend the dash.
    /// </summary>
    public readonly struct ReflexDecision
    {
        /// <summary> False when the bot could not decide at all - no camera, no cells, no level. The
        /// caller answers with "no input" rather than with a direction of zero, which is a different
        /// statement (a deliberate stand-still). </summary>
        public readonly bool Valid;

        /// <summary> World point the bot is heading for. </summary>
        public readonly float2 Target;

        /// <summary> Normalized direction to it, or zero inside the deadband. </summary>
        public readonly float2 Direction;

        public readonly bool DashPressed;

        /// <summary> Why the dash was spent, for diagnostics. </summary>
        public readonly ReflexDashReason DashReason;

        /// <summary> Decayed-min clearance at the target, in world units. Negative means the bot is
        /// choosing the least bad option and expects to be hit. </summary>
        public readonly float Clearance;

        /// <summary> How many slots the window actually covered - the horizon this decision had. </summary>
        public readonly int Slots;

        /// <summary> How long the bot believes it has before the cell it is standing in becomes
        /// lethal. Infinity when nothing is coming. </summary>
        public readonly float SecondsToImpact;

        /// <summary> Whether the exact narrowphase overrode the grid's heading. Diagnostics only - a
        /// run where this never fires is a run the grid got right on its own, and a run where it fires
        /// constantly is a grid too coarse for the level. </summary>
        public readonly bool Deflected;

        // THE TWO NUMBERS THAT TELL "THERE IS NOWHERE TO GO" APART FROM "I CANNOT GET THERE", which
        // read identically in every other field here and want opposite fixes. If the whole frame is
        // lethal the bot's mistake was made much earlier and somewhere else; if a roomy cell exists
        // and the bot did not take it, the reach filter or the route is what refused it.

        /// <summary> How many cells of the whole collapsed grid are not lethal, whether or not the bot
        /// could reach them. Diagnostics only. </summary>
        public readonly int SafeCells;

        /// <summary> The best clearance anywhere in the grid, ignoring reach entirely. Diagnostics
        /// only; compare against <see cref="Clearance"/>. </summary>
        public readonly float BestAnywhere;

        // A DASH WITH NOWHERE TO GO IS NOT A DASH, AND THE DECISION SAYS SO RATHER THAN THE AVATAR
        // DISCOVERING IT. The engine refuses a dash that carries no direction outright - the public
        // DocsPublic/en/docs/1_game/6_avatar.md, "The dash": a direction player holding nothing gets no dash, no cooldown and
        // no window, and the press simply evaporates. The bot drives in direction mode
        // (AvatarInput.FromDirection), so the vector below IS what it holds, and a press riding an
        // empty one used to disappear inside AvatarMovement - silently, and after the diagnostics had
        // already counted a dash that never happened. PickReflexTargetJob's own `wantsToTravel` is the
        // rule that normally prevents it; this is the same rule stated where it cannot be bypassed,
        // for every other construction site (ReflexLookahead.Deflect returns a decision untouched when
        // the heading is empty, which is exactly the launch tick that would have lost the press).
        //
        // THE OTHER HALF WAS CONSIDERED AND REJECTED: inventing a bearing so the press survives fires
        // a dash down a heading nothing checked, which is precisely what the DashLanding pass exists
        // to stop. Not pressing costs nothing - a refused dash spends neither cooldown nor i-frames.
        //
        // The cursor-mode sizing (AvatarMovement.ResolveDashFraction, floored at
        // AvatarRules.MinDashFraction) is a different rule and does NOT
        // apply here: a direction dash is always the full 7.5 u, so the bot has no distance question
        // to answer at all.

        public ReflexDecision(bool valid, float2 target, float2 direction, bool dashPressed,
            ReflexDashReason dashReason, float clearance, int slots, float secondsToImpact,
            bool deflected = false, int safeCells = 0, float bestAnywhere = 0f)
        {
            var dashes = dashPressed && math.lengthsq(direction) > 0f;

            SafeCells = safeCells;
            BestAnywhere = bestAnywhere;
            Valid = valid;
            Target = target;
            Direction = direction;
            DashPressed = dashes;
            DashReason = dashes ? dashReason : ReflexDashReason.None;
            Clearance = clearance;
            Slots = slots;
            SecondsToImpact = secondsToImpact;
            Deflected = deflected;
        }

        /// <summary> The same decision with its heading replaced by the narrowphase. </summary>
        public ReflexDecision Deflect(float2 direction)
            => new(Valid, Target, direction, DashPressed, DashReason, Clearance, Slots,
                SecondsToImpact, true, SafeCells, BestAnywhere);

        public static ReflexDecision None => default;

        /// <summary> Is the bot expecting to take a hit whatever it does? </summary>
        public bool IsCornered => Valid && Clearance < 0f;
    }
}