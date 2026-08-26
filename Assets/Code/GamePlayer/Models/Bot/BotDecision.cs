using Unity.Mathematics;

namespace BH.GamePlayer.Models.Bot
{
    // What the bot decided this tick, as plain data. It is deliberately NOT an AvatarInput: that type
    // lives in Services.Shared, which this assembly sits below and cannot see. The Services layer does
    // the one-line conversion, and that boundary is also what keeps every rule here testable in
    // GamePlayer.Tests rather than in an assembly that has no test project at all.

    /// <summary>
    /// One frame of bot output: where to go, which way that is, and whether to spend the dash.
    /// </summary>
    public readonly struct BotDecision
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
        public readonly BotDashReason DashReason;

        /// <summary> Decayed-min clearance at the target, in world units. Negative means the bot is
        /// choosing the least bad option and expects to be hit. </summary>
        public readonly float Clearance;

        /// <summary> How many slots the window actually covered - the horizon this decision had. </summary>
        public readonly int Slots;

        /// <summary> How long the bot believes it has before the cell it is standing in becomes
        /// lethal. Infinity when nothing is coming. </summary>
        public readonly float SecondsToImpact;

        public BotDecision(bool valid, float2 target, float2 direction, bool dashPressed,
            BotDashReason dashReason, float clearance, int slots, float secondsToImpact)
        {
            Valid = valid;
            Target = target;
            Direction = direction;
            DashPressed = dashPressed;
            DashReason = dashReason;
            Clearance = clearance;
            Slots = slots;
            SecondsToImpact = secondsToImpact;
        }

        public static BotDecision None => default;

        /// <summary> Is the bot expecting to take a hit whatever it does? </summary>
        public bool IsCornered => Valid && Clearance < 0f;
    }
}
